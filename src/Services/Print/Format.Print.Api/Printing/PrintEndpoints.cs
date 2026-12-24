using System.Security.Claims;
using Format.Layout;
using Format.Print.Api.Cups;
using Format.Print.Api.Data;
using Format.Print.Api.Storage;
using Format.Security;
using Microsoft.EntityFrameworkCore;

namespace Format.Print.Api.Printing;

public static class PrintEndpoints
{
    public const int MaxCopies = 100;
    public const int MaxItems = 500;

    /// <summary>
    /// Заказ после проверок: строки без повторов, сведения о чертежах, размеры печати, выбранные вручную,
    /// и раскладка.
    /// </summary>
    private sealed record ResolvedRequest(
        IReadOnlyList<PrintItemRequest> Items,
        Dictionary<Guid, StorageDrawing> Drawings,
        Dictionary<Guid, DrawingFormat> PrintSizes,
        PrintPlan Plan);

    public sealed record AdminQueueDto(IReadOnlyList<OrderDto> Active, IReadOnlyList<OrderDto> Failed);
    
    public static IEndpointRouteBuilder MapPrintEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/print");
        
        group.MapPost("/preview", Preview);
        group.MapPost("/orders", CreateOrder);
        group.MapPost("/orders/{id:guid}/cancel", CancelOrder);
        group.MapGet("/orders", ListMyOrders);
        group.MapGet("/orders/{id:guid}", GetOrder);
        group.MapPost("/orders/{id:guid}/retry", RetryOrder);
        group.MapGet("/queue", GetSharedQueue);
        
        var admin = app.MapGroup("/print/admin").RequireAuthorization(FormatAuthentication.AdminPolicy);
        admin.MapGet("/queue", GetQueue);
        admin.MapGet("/orders", ListAllOrders);

        return app;
    }

    private static async Task<IResult> ListAllOrders(
        PrintDbContext db,
        CancellationToken ct,
        int page = 1,
        int pageSize = 50,
        OrderStatus[]? status = null,
        Guid? userId = null,
        string? search = null)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.Orders.AsNoTracking();

        if (status is { Length: > 0 })
            query = query.Where(o => status.Contains(o.Status));

        if (userId is not null)
            query = query.Where(o => o.CreatedById == userId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            // Номер в интерфейсе: «ПЧ-1001» по-русски, «PJ-1001» по-английски
            var digits = term.StartsWith("ПЧ-", StringComparison.OrdinalIgnoreCase)
                || term.StartsWith("PJ-", StringComparison.OrdinalIgnoreCase)
                    ? term[3..]
                    : term;

            if (long.TryParse(digits, out var number))
            {
                query = query.Where(o => o.Number == number);
            }
            else
            {
                var pattern = $"%{term}%";
                query = query.Where(o =>
                    EF.Functions.ILike(o.Title, pattern) ||
                    EF.Functions.ILike(o.CreatedByName, pattern) ||
                    EF.Functions.ILike(o.CreatedByDepartment, pattern));
            }
        }

        var total = await query.CountAsync(ct);

        var orders = await query
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Results.Ok(new PagedResult<OrderDto>([.. orders.Select(OrderDto.From)], total, page, pageSize));
    }
    
    /// <summary>
    /// Общая очередь для всех сотрудников - только посмотреть, кто впереди.
    /// Управлять чужими заказами по ней нельзя: их идентификаторы не отдаются, а отмена и повтор
    /// и так проверяют владельца.
    /// </summary>
    private static async Task<IResult> GetSharedQueue(ClaimsPrincipal user, PrintDbContext db, CancellationToken ct)
    {
        var orders = await db.Orders
            .AsNoTracking()
            .Include(o => o.Jobs)
            .Where(o => o.Status == OrderStatus.Queued
                        || o.Status == OrderStatus.Processing
                        || o.Status == OrderStatus.Printing)
            .OrderBy(o => o.CreatedAt)
            .ToListAsync(ct);

        var viewerId = user.GetUserId();

        return Results.Ok(new SharedQueueDto([.. orders.Select(o => QueueEntryDto.From(o, viewerId))]));
    }

    private static async Task<IResult> GetQueue(PrintDbContext db, TimeProvider time, CancellationToken ct)
    {
        var active = await db.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Items)
            .Include(o => o.Jobs)
            .Where(o => o.Status == OrderStatus.Queued
                        || o.Status == OrderStatus.Processing
                        || o.Status == OrderStatus.Printing)
            .OrderBy(o => o.CreatedAt)
            .ToListAsync(ct);

        var weekAgo = time.GetUtcNow().AddDays(-7);

        var failed = await db.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Items)
            .Include(o => o.Jobs)
            .Where(o => o.Status == OrderStatus.Failed && o.CompletedAt >= weekAgo)
            .OrderByDescending(o => o.CompletedAt)
            .Take(20)
            .ToListAsync(ct);

        return Results.Ok(new AdminQueueDto(
            [.. active.Select(OrderDto.From)],
            [.. failed.Select(OrderDto.From)]));
    }
    
    private static async Task<IResult> Preview(
        PrintRequest request, StorageClient storage, LayoutPlanner planner, PlotterSettings settings, CancellationToken ct)
    {
        var (resolved, error) = await ResolveAsync(request, storage, planner, settings, ct);

        return error ?? Results.Ok(PreviewDto.From(resolved!.Plan, resolved.Drawings));
    }

    private static async Task<IResult> CreateOrder(
        PrintRequest request,
        ClaimsPrincipal user,
        StorageClient storage,
        LayoutPlanner planner,
        PlotterSettings settings,
        PrintDbContext db,
        Spool spool,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var (resolved, error) = await ResolveAsync(request, storage, planner, settings, ct);
        if (error is not null)
            return error;
        
        var title = string.IsNullOrWhiteSpace(request.Title) ? DefaultTitle(resolved!) : request.Title.Trim();
        if (title.Length > 200)
            return BadRequest(Lang.T("Название заказа слишком длинное (максимум 200 символов).", "The job title is too long (200 characters at most)."));

        var orderId = Guid.NewGuid();
        Directory.CreateDirectory(spool.OrderDirectory(orderId));

        // 1. Копируем файлы в спул - пока пользователь здесь и его токен действителен
        try
        {
            var parallel = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct };

            await Parallel.ForEachAsync(resolved!.Drawings.Keys, parallel, async (drawingId, token) =>
                await storage.DownloadAsync(drawingId, spool.DrawingFile(orderId, drawingId), token));
        }
        catch (HttpRequestException ex)
        {
            spool.DeleteOrder(orderId);
            loggerFactory.CreateLogger("Orders").LogError(ex, "Не удалось скачать файлы для заказа {OrderId}", orderId);

            return Results.Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: Lang.T("Не удалось получить файлы чертежей из хранилища. Попробуйте ещё раз.", "Could not get the drawing files from storage. Please try again."));
        }
        catch
        {
            spool.DeleteOrder(orderId);
            throw;
        }

        // 2. Сохраняем заказ - с этого момента его видит обработчик очереди
        var order = new PrintOrder
        {
            Id = orderId,
            Status = OrderStatus.Queued,
            CreatedById = user.GetUserId(),
            CreatedByName = user.GetDisplayName(),
            Title = title,
            CreatedByDepartment = user.GetDepartment(),
            CreatedAt = time.GetUtcNow(),
            TotalRollLengthMm = resolved.Plan.TotalRollLength,
            SheetCount = resolved.Plan.Sheets.Count,
            // Столько документов уйдёт на офисный принтер: листы одного формата идут одним документом
            OfficeJobCount = OfficeBatch.Group(resolved.Plan.OfficeJobs).Count,
            Punch = request.Punch
                    && resolved.Plan.OfficeJobs.Any(j => j.Format.Name == CupsClient.PunchableFormat),
            Monochrome = request.Monochrome,
            Items =
            [
                .. resolved.Items.Select((item, index) =>
                {
                    var drawing = resolved.Drawings[item.DrawingId];
                    var printSize = resolved.PrintSizes.GetValueOrDefault(item.DrawingId);
                    var (printWidth, printHeight) = printSize is null
                        ? ((double?)null, (double?)null)
                        : PrintSize.Orient(printSize, drawing.WidthMm, drawing.HeightMm);

                    return new PrintOrderItem
                    {
                        Id = Guid.NewGuid(),
                        OrderId = orderId,
                        Position = index,
                        DrawingId = item.DrawingId,
                        FileName = drawing.FileName,
                        PageNumber = drawing.PageNumber,
                        Format = drawing.Format,
                        WidthMm = drawing.WidthMm,
                        HeightMm = drawing.HeightMm,
                        PrintFormat = printSize?.Name,
                        PrintWidthMm = printWidth,
                        PrintHeightMm = printHeight,
                        Copies = item.Copies,
                    };
                })
            ],
        };

        db.Orders.Add(order);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            spool.DeleteOrder(orderId);
            throw;
        }

        return Results.Created($"/print/orders/{order.Id}", OrderDto.From(order));
    }
    
    private static async Task<IResult> RetryOrder(
        Guid id, ClaimsPrincipal user, PrintDbContext db, Spool spool, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
            return Results.NotFound();

        if (order.CreatedById != user.GetUserId() && !user.IsAdmin())
            return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: Lang.T("Это чужой заказ.", "This job belongs to someone else."));

        if (order.Status != OrderStatus.Failed)
            return Conflict(Lang.T("Повторить можно только заказ, завершившийся ошибкой.", "Only a job that ended with an error can be retried."));

        if (!Directory.Exists(spool.OrderDirectory(id)))
            return Conflict(Lang.T("Файлы заказа уже удалены. Создайте заказ заново.", "The job files have already been deleted. Create the job again."));

        // Два изменения должны случиться вместе - открываем транзакцию явно
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var updated = await db.Orders
            .Where(o => o.Id == id && o.Status == OrderStatus.Failed)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Queued)
                .SetProperty(o => o.Error, (string?)null)
                .SetProperty(o => o.StartedAt, (DateTimeOffset?)null)
                .SetProperty(o => o.CompletedAt, (DateTimeOffset?)null), ct);

        if (updated == 0)
            return Conflict(Lang.T("Заказ уже повторяется.", "The job is already being retried."));

        await db.Jobs
            .Where(j => j.OrderId == id && (j.Status == JobStatus.Failed || j.Status == JobStatus.Cancelled))
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, JobStatus.Replaced), ct);

        await transaction.CommitAsync(ct);

        return Results.Accepted($"/print/orders/{id}");
    }

    private static async Task<IResult> ListMyOrders(
        ClaimsPrincipal user,
        PrintDbContext db,
        CancellationToken ct,
        int page = 1,
        int pageSize = 20,
        OrderStatus[]? status = null)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var userId = user.GetUserId();
        var query = db.Orders.AsNoTracking().Where(o => o.CreatedById == userId);
        
        if (status is { Length: > 0 })
            query = query.Where(o => status.Contains(o.Status));

        var total = await query.CountAsync(ct);

        var orders = await query
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Results.Ok(new PagedResult<OrderDto>(orders.Select(OrderDto.From).ToList(), total, page, pageSize));
    }

    private static async Task<IResult> GetOrder(Guid id, ClaimsPrincipal user, PrintDbContext db, CancellationToken ct)
    {
        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.Jobs)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
            return Results.NotFound();

        if (order.CreatedById != user.GetUserId() && !user.IsAdmin())
            return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: Lang.T("Это чужой заказ.", "This job belongs to someone else."));

        return Results.Ok(OrderDto.From(order));
    }

    /// <summary>Общие проверки и раскладка для предпросмотра и заказа. Возвращает либо результат, либо ошибку.</summary>
    private static async Task<(ResolvedRequest? Resolved, IResult? Error)> ResolveAsync(
        PrintRequest request, StorageClient storage, LayoutPlanner planner, PlotterSettings settings, CancellationToken ct)
    {
        var raw = request.Items ?? [];

        if (raw.Count == 0)
            return (null, BadRequest(Lang.T("Выберите хотя бы один чертёж.", "Choose at least one drawing.")));

        if (raw.Count > MaxItems)
            return (null, BadRequest(Lang.T($"Слишком много чертежей в одном заказе (максимум {MaxItems}).", $"Too many drawings in one job ({MaxItems} at most).")));

        // Один чертёж в нескольких строках - складываем копии, сохраняя порядок первого появления.
        // Размер печати у одного чертежа должен быть один: в раскладке чертёж - это один лист.
        var groups = raw.GroupBy(i => i.DrawingId).ToList();

        if (groups.Any(g => g.Select(i => (i.PrintFormat, i.PrintWidthMm, i.PrintHeightMm)).Distinct().Count() > 1))
            return (null, BadRequest(Lang.T("Один и тот же чертёж указан с разными размерами печати.", "The same drawing is given with different print sizes.")));

        var items = groups
            .Select(g => g.First() with { Copies = g.Sum(i => i.Copies) })
            .ToList();

        if (items.Any(i => i.Copies is < 1 or > MaxCopies))
            return (null, BadRequest(Lang.T($"Количество копий должно быть от 1 до {MaxCopies}.", $"The number of copies must be from 1 to {MaxCopies}.")));

        // Размеры печати, выбранные вручную
        var printSizes = new Dictionary<Guid, DrawingFormat>();
        foreach (var item in items)
        {
            var check = PrintSize.Resolve(item.PrintFormat, item.PrintWidthMm, item.PrintHeightMm, settings);
            if (!check.IsValid)
                return (null, BadRequest(check.Error!));

            if (check.Format is not null)
                printSizes[item.DrawingId] = check.Format;
        }

        var found = await storage.LookupAsync(items.Select(i => i.DrawingId).ToList(), ct);
        var drawings = found.ToDictionary(d => d.Id);

        var missing = items.Where(i => !drawings.ContainsKey(i.DrawingId)).Select(i => i.DrawingId).ToList();
        if (missing.Count > 0)
            return (null, Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: Lang.T("Некоторые чертежи не найдены - возможно, их удалили.", "Some drawings were not found - they may have been deleted."),
                extensions: new Dictionary<string, object?> { ["missingDrawingIds"] = missing }));

        // Лист нестандартного размера сам по себе не печатается: нужен размер, в который его вписать
        var unsized = items
            .Where(i => !printSizes.ContainsKey(i.DrawingId) && !FormatCatalog.IsStandard(drawings[i.DrawingId].Format))
            .Select(i => drawings[i.DrawingId])
            .ToList();

        if (unsized.Count > 0)
            return (null, Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: Lang.T(
                    $"Лист {unsized[0].Format} мм («{unsized[0].FileName}», лист {unsized[0].PageNumber}) нестандартного размера - выберите, в каком размере его печатать.",
                    $"The sheet {unsized[0].Format} mm («{unsized[0].FileName}», sheet {unsized[0].PageNumber}) has a non-standard size - choose the size to print it at."),
                extensions: new Dictionary<string, object?> { ["unsizedDrawingIds"] = unsized.Select(d => d.Id).ToList() }));

        var plan = planner.Plan(items.Select(i =>
        {
            var drawing = drawings[i.DrawingId];

            if (!printSizes.TryGetValue(i.DrawingId, out var printSize))
                return new PrintItem(
                    i.DrawingId, FormatCatalog.Get(drawing.Format), i.Copies, drawing.WidthMm, drawing.HeightMm);

            // Чертёж займёт ровно выбранный размер
            var (width, height) = PrintSize.Orient(printSize, drawing.WidthMm, drawing.HeightMm);
            return new PrintItem(i.DrawingId, printSize, i.Copies, width, height);
        }));

        return (new ResolvedRequest(items, drawings, printSizes, plan), null);
    }
    
    private static async Task<IResult> CancelOrder(
        Guid id,
        ClaimsPrincipal user,
        PrintDbContext db,
        CupsClient cups,
        Spool spool,
        TimeProvider time,
        CancellationToken ct)
    {
        var order = await db.Orders
            .Include(o => o.Jobs)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
            return Results.NotFound();

        if (order.CreatedById != user.GetUserId() && !user.IsAdmin())
            return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: Lang.T("Это чужой заказ.", "This job belongs to someone else."));

        var now = time.GetUtcNow();

        switch (order.Status)
        {
            case OrderStatus.Queued:
            {
                // Условный UPDATE: обработчик мог забрать заказ в эту же долю секунды
                var updated = await db.Orders
                    .Where(o => o.Id == id && o.Status == OrderStatus.Queued)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, OrderStatus.Cancelled)
                        .SetProperty(o => o.CompletedAt, (DateTimeOffset?)now), ct);

                if (updated == 0)
                    return Conflict(Lang.T("Заказ уже начал отправляться на печать. Попробуйте отменить через несколько секунд.", "The job has started being sent to print. Try cancelling in a few seconds."));

                spool.DeleteOrder(id);
                return Results.NoContent();
            }

            case OrderStatus.Processing:
                return Conflict(Lang.T("Заказ сейчас отправляется на печать. Попробуйте отменить через несколько секунд.", "The job is being sent to print right now. Try cancelling in a few seconds."));

            case OrderStatus.Printing:
            {
                foreach (var job in order.Jobs.Where(j => j.Status == JobStatus.Pending))
                {
                    // Лист для ПК плоттера: служба узнает об отмене при следующем сообщении о нём
                    // и остановит печать, если успеет
                    var cancelled = job.IsAgentJob || await cups.CancelJobAsync(job.CupsJobId, ct);

                    job.Status = cancelled ? JobStatus.Cancelled : JobStatus.Completed;
                    job.CompletedAt = now;
                    job.StateMessage = null;
                }

                order.Status = order.Jobs.Any(j => j.Status == JobStatus.Cancelled)
                    ? OrderStatus.Cancelled
                    : OrderStatus.Completed;
                order.CompletedAt = now;

                await db.SaveChangesAsync(ct);
                spool.DeleteOrder(id);

                return Results.NoContent();
            }

            default:
                return Conflict(Lang.T("Заказ уже завершён.", "The job has already finished."));
        }
    }
    
    /// <summary>«Генплан» или «Генплан и ещё 2» - по именам файлов заказа.</summary>
    private static string DefaultTitle(ResolvedRequest resolved)
    {
        var files = resolved.Items
            .Select(i => resolved.Drawings[i.DrawingId].FileName)
            .Distinct()
            .ToList();

        var first = Path.GetFileNameWithoutExtension(files[0]);
        if (first.Length > 150)
            first = first[..150];

        return files.Count == 1 ? first : Lang.T($"{first} и ещё {files.Count - 1}", $"{first} and {files.Count - 1} more");
    }

    private static IResult Conflict(string title) =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict, title: title);
    private static IResult BadRequest(string title) =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: title);
}