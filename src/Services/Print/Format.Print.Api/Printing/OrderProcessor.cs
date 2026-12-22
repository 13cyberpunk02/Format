using Format.Layout;
using Format.Print.Api.Composition;
using Format.Print.Api.Cups;
using Format.Print.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Format.Print.Api.Printing;

public sealed class OrderProcessor(
    PrintDbContext db,
    LayoutPlanner planner,
    SheetComposer composer,
    DocumentMerger merger,
    DrawingFitter fitter,
    CupsClient cups,
    Spool spool,
    IOptions<PlotterAgentOptions> agentOptions,
    TimeProvider time,
    ILogger<OrderProcessor> logger)
{
    /// <summary>Заказы, брошенные на середине при остановке сервиса, - в Failed (см. объяснение выше).</summary>
    public async Task RecoverInterruptedAsync(CancellationToken ct)
    {
        var count = await db.Orders
            .Where(o => o.Status == OrderStatus.Processing)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Failed)
                .SetProperty(o => o.Error,
                    "Обработка прервана перезапуском сервиса печати. Проверьте, что уже напечаталось, и при необходимости повторите заказ.")
                .SetProperty(o => o.CompletedAt, time.GetUtcNow()), ct);

        if (count > 0)
            logger.LogWarning("Заказов, прерванных при остановке сервиса: {Count}. Они помечены как Failed.", count);
    }

    /// <summary>Взять и обработать следующий заказ. false - очередь пуста.</summary>
    public async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        var orderId = await ClaimNextAsync(ct);
        if (orderId is null)
            return false;

        var order = await db.Orders
            .Include(o => o.Items)
            .Include(o => o.Jobs)
            .FirstAsync(o => o.Id == orderId, ct);

        logger.LogInformation("Обработка заказа {OrderId} от {User}", order.Id, order.CreatedByName);

        try
        {
            await SendToPrintersAsync(order, ct);

            order.Status = OrderStatus.Printing;
            await db.SaveChangesAsync(CancellationToken.None);

            logger.LogInformation("Заказ {OrderId}: отправлено заданий - {Count}", order.Id, order.Jobs.Count);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            logger.LogError(ex, "Заказ {OrderId} не удалось обработать", order.Id);

            var error = ex switch
            {
                CupsException cupsError => cupsError.Message,
                HttpRequestException => "Сервер печати (CUPS) недоступен.",
                _ => "Не удалось подготовить или отправить печать. Подробности - в журнале сервиса печати.",
            };
            
            await db.Orders
                .Where(o => o.Id == order.Id)
                .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, OrderStatus.Failed)
                        .SetProperty(o => o.Error, error)
                        .SetProperty(o => o.CompletedAt, (DateTimeOffset?)time.GetUtcNow()),
                    CancellationToken.None);
        }

        return true;
    }

    private async Task<Guid?> ClaimNextAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();

        var ids = await db.Database.SqlQuery<Guid>($"""
            UPDATE orders
            SET status = 'Processing', started_at = {now}
            WHERE id = (
                SELECT id FROM orders
                WHERE status = 'Queued'
                ORDER BY created_at
                FOR UPDATE SKIP LOCKED
                LIMIT 1)
            RETURNING id AS "Value"
            """).ToListAsync(ct);

        return ids.Count == 0 ? null : ids[0];
    }

    private async Task SendToPrintersAsync(PrintOrder order, CancellationToken ct)
    {
        var files = order.Items.ToDictionary(i => i.DrawingId, i => spool.DrawingFile(order.Id, i.DrawingId));

        var missing = files.Values.Count(path => !File.Exists(path));
        if (missing > 0)
            throw new InvalidOperationException($"В спуле заказа {order.Id} не хватает файлов: {missing}.");

        var sheetsDirectory = Path.Combine(spool.OrderDirectory(order.Id), "sheets");
        Directory.CreateDirectory(sheetsDirectory);

        // Размер печати выбран вручную: вписываем чертёж в страницу этого размера, дальше она печатается 1:1,
        // как обычный лист
        foreach (var item in order.Items.Where(i => i.PrintFormat is not null))
        {
            var fitted = Path.Combine(sheetsDirectory, $"fitted-{item.DrawingId:N}.pdf");
            await using (var output = File.Create(fitted))
            {
                fitter.Fit(files[item.DrawingId], item.PrintWidthMm!.Value, item.PrintHeightMm!.Value, output);
            }

            files[item.DrawingId] = fitted;
        }

        // Раскладка заново - по строкам заказа, без обращения к сервису хранения.
        // Строки берём в том порядке, в каком их выбрал пользователь: база возвращает их как придётся,
        // а от порядка зависит, в какой последовательности листы выйдут из принтера.
        var plan = planner.Plan(order.Items.OrderBy(i => i.Position).Select(i => i.PrintFormat is null
            ? new PrintItem(i.DrawingId, FormatCatalog.Get(i.Format), i.Copies, i.WidthMm, i.HeightMm)
            : new PrintItem(i.DrawingId, i.PrintedFormat(), i.Copies, i.PrintWidthMm, i.PrintHeightMm)));

        var items = order.Items.ToDictionary(i => i.DrawingId);
        var orderLabel = order.Id.ToString("N")[..8];

        // При повторе: всё, что уже напечатано или стоит в очереди CUPS, второй раз не отправляем
        var alreadySent = order.Jobs
            .Where(j => j.Status is JobStatus.Completed or JobStatus.Pending)
            .Select(j => j.Key)
            .ToHashSet();

        var skipped = 0;

        // Офисный принтер: подряд идущие листы одного формата - одним документом, в порядке заказа
        var batches = OfficeBatch.Group(plan.OfficeJobs, alreadySent);
        skipped += plan.OfficeJobs.Count - batches.Sum(b => b.Pages.Count);

        for (var n = 0; n < batches.Count; n++)
        {
            var batch = batches[n];
            if (alreadySent.Contains(batch.Key))
            {
                skipped++;
                continue;
            }

            var description = DescribeOffice(batch, items);
            var punch = order.Punch && batch.Format.Name == CupsClient.PunchableFormat;
            if (punch)
                description += " · перфорация";
            if (order.Monochrome)
                description += " · ч/б";

            // Один лист - файл из спула как есть; несколько - склеиваем в один документ
            var path = files[batch.Pages[0].DrawingId];
            var merged = batch.Pages.Count > 1;
            if (merged)
            {
                path = Path.Combine(sheetsDirectory, $"office-{n + 1:000}.pdf");
                await using var output = File.Create(path);
                merger.Merge(batch.Pages.Select(p => files[p.DrawingId]), output);
            }

            try
            {
                await using var pdf = File.OpenRead(path);
                var cupsJobId = await cups.PrintOfficeAsync(
                    batch.Format, pdf, batch.Copies, batch.Pages.Count,
                    $"Заказ {orderLabel}: {description}", punch, order.Monochrome, ct);

                await RecordJobAsync(order, cupsJobId, batch.Key, "office", description, batch.Copies);
            }
            finally
            {
                // CUPS уже сохранил себе копию задания
                if (merged)
                    File.Delete(path);
            }
        }

        // Плоттер: одинаковые листы - одним заданием с несколькими копиями
        var sheetGroups = plan.Sheets.GroupBy(SheetKey).ToList();

        for (var n = 0; n < sheetGroups.Count; n++)
        {
            var key = $"sheet:{sheetGroups[n].Key}";
            if (alreadySent.Contains(key))
            {
                skipped++;
                continue;
            }

            var sheet = sheetGroups[n].First();
            var copies = sheetGroups[n].Count();
            var description = $"Лист {n + 1} из {sheetGroups.Count}: {Describe(sheet)}";
            if (order.Monochrome)
                description += " · ч/б";

            // Лист для службы на ПК: файл остаётся в спуле, пока служба его не напечатает
            if (agentOptions.Value.Enabled)
            {
                var jobId = Guid.NewGuid();
                var sheetFile = $"sheets/plotter-{jobId:N}.pdf";

                await using (var output = File.Create(Path.Combine(spool.OrderDirectory(order.Id), sheetFile)))
                {
                    composer.Compose(sheet, files, output);
                }

                await RecordJobAsync(order, cupsJobId: 0, key, "plotter", description, copies, jobId, sheetFile);
                continue;
            }

            var path = Path.Combine(sheetsDirectory, $"sheet-{n + 1:000}.pdf");

            await using (var output = File.Create(path))
            {
                composer.Compose(sheet, files, output);
            }

            try
            {
                await using var pdf = File.OpenRead(path);
                var cupsJobId = await cups.PrintPlotterSheetAsync(
                    sheet, pdf, copies, $"Заказ {orderLabel}: {description}", order.Monochrome, ct);

                await RecordJobAsync(order, cupsJobId, key, "plotter", description, copies);
            }
            finally
            {
                // CUPS уже сохранил себе копию задания
                File.Delete(path);
            }
        }
        if (skipped > 0)
            logger.LogInformation("Заказ {OrderId}: пропущено уже отправленных заданий - {Count}", order.Id, skipped);
    }

    /// <summary>Запомнить отправленное задание сразу - даже если следующий лист упадёт.</summary>
    private async Task RecordJobAsync(
        PrintOrder order, int cupsJobId, string key, string printer, string description, int copies,
        Guid? id = null, string? sheetFile = null)
    {
        db.Jobs.Add(new PrintJob
        {
            Id = id ?? Guid.NewGuid(),
            OrderId = order.Id,
            CupsJobId = cupsJobId,
            SheetFile = sheetFile,
            Key = key,
            Printer = printer,
            Description = description,
            Copies = copies,
            Status = JobStatus.Pending,
            CreatedAt = time.GetUtcNow(),
        });

        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>«Проект.pdf, листы 1-16 (A4)» или «12 листов из 3 файлов (A4)».</summary>
    internal static string DescribeOffice(OfficeBatch batch, IReadOnlyDictionary<Guid, PrintOrderItem> items)
    {
        var pages = batch.Pages.Select(p => items[p.DrawingId]).ToList();
        var format = batch.Format.Name;

        if (pages.Count == 1)
            return $"{pages[0].FileName}, лист {pages[0].PageNumber} ({format})";

        var fileNames = pages.Select(p => p.FileName).Distinct().ToList();
        var description = fileNames.Count == 1
            ? $"{fileNames[0]}, листы {PageRanges(pages.Select(p => p.PageNumber))} ({format})"
            : $"{pages.Count} листов из {fileNames.Count} файлов ({format})";

        // Длинный перечень листов не должен переполнить поле описания
        return description.Length <= 400
            ? description
            : $"{fileNames[0]}, {pages.Count} листов ({format})";
    }

    /// <summary>1, 2, 3, 7, 9, 10 → «1-3, 7, 9-10». Порядок листов сохраняется.</summary>
    internal static string PageRanges(IEnumerable<int> pageNumbers)
    {
        var ranges = new List<string>();
        int? start = null, previous = null;

        void Close()
        {
            if (start is null) return;
            ranges.Add(start == previous ? $"{start}" : $"{start}-{previous}");
        }

        foreach (var number in pageNumbers)
        {
            if (previous is not null && number == previous + 1)
            {
                previous = number;
                continue;
            }

            Close();
            start = previous = number;
        }

        Close();
        return string.Join(", ", ranges);
    }

    private static string SheetKey(PlotterSheet sheet) =>
        string.Join('|', sheet.Placements.Select(p => $"{p.DrawingId}:{p.X}:{p.Y}:{p.Width}:{p.Height}")) + $"|{sheet.Length}";

    private static string Describe(PlotterSheet sheet) =>
        $"{string.Join(" + ", sheet.Placements.Select(p => p.Format.Name))}, {sheet.Length:0} мм";
}