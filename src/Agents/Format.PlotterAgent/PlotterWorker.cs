using Microsoft.Extensions.Options;

namespace Format.PlotterAgent;

/// <summary>
/// Основной цикл: забирать листы с сервера и класть их в очередь Windows - сразу несколько
/// (<see cref="AgentOptions.MaxInFlight"/>), чтобы плоттер печатал их подряд, без прочистки головки
/// между листами. За каждым листом следим по номеру задания в Windows и сообщаем серверу, что с ним:
/// <list type="bullet">
/// <item>пока задание в очереди Windows - его состояние оттуда, отменить его ещё можно;</item>
/// <item>ушло на плоттер - печатается; плоттер берёт задания по одному, поэтому лист считается
/// напечатанным, когда плоттер взял следующий;</item>
/// <item>последний лист напечатан, когда плоттер освободился (SNMP).</item>
/// </list>
/// </summary>
public sealed class PlotterWorker(
    ServerClient server,
    SheetPrinter printer,
    IOptions<AgentOptions> options,
    ILogger<PlotterWorker> logger) : BackgroundService
{
    private static readonly TimeSpan ErrorDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(3);

    /// <summary>Листы, отправленные в Windows и ещё не напечатанные, в порядке отправки.</summary>
    private readonly List<Sheet> _sheets = [];

    // Слежка за последним листом на плоттере
    private bool _sawBusy;
    private DateTimeOffset? _readySince;
    private DateTimeOffset? _silentSince;

    private sealed class Sheet(AgentJob job)
    {
        public AgentJob Job { get; } = job;
        public int? WindowsJobId { get; init; }
        public bool OnPlotter { get; set; }
        public DateTimeOffset HandedAt { get; set; }
        public bool Cancelled { get; set; }
        public string? LastMessage { get; set; }
        public DateTimeOffset LastReport { get; set; } = DateTimeOffset.MinValue;
    }

    private PlotterSnmp? Plotter => string.IsNullOrWhiteSpace(options.Value.PlotterAddress)
        ? null
        : new PlotterSnmp(options.Value.PlotterAddress, options.Value.SnmpCommunity);

    private int MaxInFlight => Math.Max(1, options.Value.MaxInFlight);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var workDirectory = string.IsNullOrWhiteSpace(settings.WorkDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Format", "PlotterAgent")
            : settings.WorkDirectory;
        Directory.CreateDirectory(workDirectory);

        logger.LogInformation("Служба печати плоттера запущена: сервер {Server}, принтер «{Printer}», листов в очереди до {Max}",
            settings.ServerUrl, settings.PrinterName, MaxInFlight);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var submitted = _sheets.Count < MaxInFlight && await SubmitNextAsync(workDirectory, stoppingToken);

                if (_sheets.Count > 0)
                    await TrackAsync(stoppingToken);

                // Листы есть - проверяем часто; сервер пуст и следить не за чем - опрашиваем реже
                await Task.Delay(submitted || _sheets.Count > 0 ? CheckInterval : settings.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Сервер недоступен, ПК только проснулся и т. п. - пробуем снова через паузу
                logger.LogWarning(ex, "Не удалось связаться с сервером");
                await Task.Delay(ErrorDelay, stoppingToken);
            }
        }
    }

    /// <summary>Забрать следующий лист и отправить в очередь Windows. false - листов на сервере нет.</summary>
    private async Task<bool> SubmitNextAsync(string workDirectory, CancellationToken ct)
    {
        var job = await server.TakeNextAsync(ct);
        if (job is null)
            return false;

        var path = Path.Combine(workDirectory, $"{job.Id:N}.pdf");
        var documentName = $"{job.Name} [{job.Id.ToString("N")[..8]}]";
        logger.LogInformation("Лист {JobId}: {Name}", job.Id, job.Name);

        try
        {
            await server.DownloadAsync(job.Id, path, ct);

            // Плоттер печатает что-то не наше (например, напрямую из Windows) - первый лист ждёт, его пока можно отменить
            if (_sheets.Count == 0 && !await WaitForPlotterReadyAsync(job, ct))
                return true;

            var reply = await server.ReportAsync(job.Id, "printing", "agent-sending", ct);
            if (reply.Cancelled)
            {
                logger.LogInformation("Лист {JobId}: заказ отменён до печати", job.Id);
                return true;
            }

            var sheet = new Sheet(job)
            {
                WindowsJobId = printer.Print(path, documentName, job.Copies, job.Monochrome),
                LastMessage = "agent-sending",
                LastReport = DateTimeOffset.UtcNow,
            };

            if (_sheets.Count == 0)
                ResetPlotterWatch();

            _sheets.Add(sheet);

            // Номер задания не нашли - следить в Windows не за чем, считаем лист ушедшим на плоттер
            if (sheet.WindowsJobId is null)
                HandOver(sheet);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Служба останавливается: лист уже мог уйти в очередь Windows, сервер узнает о нём по тайм-ауту
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Лист {JobId} не напечатан", job.Id);
            await TryReportAsync(job.Id, "failed", ex.Message);
        }
        finally
        {
            // Спулер уже получил данные - файл больше не нужен
            File.Delete(path);
        }

        return true;
    }

    /// <summary>Пройтись по отправленным листам: что с ними в Windows и на плоттере.</summary>
    private async Task TrackAsync(CancellationToken ct)
    {
        var printerName = options.Value.PrinterName;
        var queue = WindowsQueue.Snapshot(printerName);

        foreach (var sheet in _sheets.Where(s => !s.OnPlotter).ToList())
        {
            var windowsJobId = sheet.WindowsJobId!.Value;
            if (!queue.TryGetValue(windowsJobId, out var message))
            {
                HandOver(sheet);
                continue;
            }

            if (await ReportAsync(sheet, message, ct))
            {
                var removed = WindowsQueue.Cancel(printerName, windowsJobId);
                logger.LogInformation("Лист {JobId}: заказ отменён, задание в Windows {Result}",
                    sheet.Job.Id, removed ? "отменено" : "уже ушло на плоттер");

                if (removed)
                    _sheets.Remove(sheet);
                else
                    HandOver(sheet);
            }
        }

        // Плоттер берёт задания по одному: раз он взял следующий лист, предыдущие напечатаны
        var onPlotter = _sheets.Where(s => s.OnPlotter).ToList();
        foreach (var sheet in onPlotter.SkipLast(1))
            await CompleteAsync(sheet, ct);

        if (onPlotter.Count > 0)
            await WatchLastAsync(onPlotter[^1], ct);
    }

    /// <summary>Лист ушёл из очереди Windows на плоттер.</summary>
    private void HandOver(Sheet sheet)
    {
        sheet.OnPlotter = true;
        sheet.HandedAt = DateTimeOffset.UtcNow;
        ResetPlotterWatch();
        logger.LogInformation("Лист {JobId} передан плоттеру", sheet.Job.Id);
    }

    private void ResetPlotterWatch()
    {
        _sawBusy = false;
        _readySince = null;
        _silentSince = null;
    }

    /// <summary>
    /// Последний лист на плоттере: напечатан, когда плоттер освободился и простоял так IdleConfirm.
    /// Пока ждём, пересылаем на сайт, что написано на экране плоттера («нет бумаги» и т. п.).
    /// </summary>
    private async Task WatchLastAsync(Sheet sheet, CancellationToken ct)
    {
        var plotter = Plotter;
        if (plotter is null)
        {
            await CompleteAsync(sheet, ct);
            return;
        }

        var settings = options.Value;
        var now = DateTimeOffset.UtcNow;
        var state = await plotter.GetStateAsync(ct);

        if (state is null)
        {
            // Не отвечает минуту - не держим очередь: считаем лист вышедшим
            _silentSince ??= now;
            if (now - _silentSince > TimeSpan.FromMinutes(1))
            {
                logger.LogWarning("Плоттер не отвечает по SNMP, лист {JobId} считаем напечатанным", sheet.Job.Id);
                await CompleteAsync(sheet, ct);
            }

            return;
        }

        _silentSince = null;
        var ready = IsReady(state);

        if (ready)
        {
            _readySince ??= now;
            if (now - _readySince >= settings.IdleConfirm && (_sawBusy || now - sheet.HandedAt >= settings.StartTimeout))
            {
                await CompleteAsync(sheet, ct);
                return;
            }
        }
        else
        {
            _sawBusy = true;
            _readySince = null;
        }

        // Лист уже в плоттере: остановить его можно только кнопкой на самом плоттере. После отмены
        // ждём дальше, чтобы знать, когда плоттер освободится.
        if (await ReportAsync(sheet, ready ? "plotter-finishing" : state.Display ?? "job-printing", ct))
            logger.LogInformation("Лист {JobId}: заказ отменён, но лист уже в плоттере", sheet.Job.Id);
    }

    private async Task CompleteAsync(Sheet sheet, CancellationToken ct)
    {
        // Сначала сервер, потом список: не дозвонились - лист остаётся и сообщим о нём на следующем круге
        if (!sheet.Cancelled)
            await server.ReportAsync(sheet.Job.Id, "completed", null, ct);

        _sheets.Remove(sheet);
        logger.LogInformation("Лист {JobId} напечатан", sheet.Job.Id);
    }

    /// <summary>
    /// Сообщить серверу состояние листа, если оно изменилось или давно не сообщали (иначе сервер
    /// закроет лист по тайм-ауту). true - заказ только что отменили.
    /// </summary>
    private async Task<bool> ReportAsync(Sheet sheet, string message, CancellationToken ct)
    {
        if (sheet.Cancelled)
            return false;

        var now = DateTimeOffset.UtcNow;
        if (message == sheet.LastMessage && now - sheet.LastReport < options.Value.ReportInterval)
            return false;

        var reply = await server.ReportAsync(sheet.Job.Id, "printing", message, ct);
        sheet.LastMessage = message;
        sheet.LastReport = now;
        sheet.Cancelled = reply.Cancelled;

        return reply.Cancelled;
    }

    /// <summary>Свободен ли плоттер: не печатает и на экране - обычный текст готовности.</summary>
    private bool IsReady(PlotterState state)
    {
        if (state.Busy)
            return false;

        var texts = options.Value.ReadyDisplay.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return texts.Length == 0 || texts.Any(t => string.Equals(state.Display, t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Перед первым листом: ждём, пока плоттер освободится. false - заказ отменили, пока ждали.</summary>
    private async Task<bool> WaitForPlotterReadyAsync(AgentJob job, CancellationToken ct)
    {
        var plotter = Plotter;
        if (plotter is null)
            return true;

        var lastReport = DateTimeOffset.MinValue;
        string? lastMessage = null;

        while (true)
        {
            var state = await plotter.GetStateAsync(ct);

            // Плоттер не отвечает по SNMP - не держим печать, отправляем как есть
            if (state is null || IsReady(state))
                return true;

            var message = state.Busy ? "plotter-busy" : state.Display;
            if (message != lastMessage || DateTimeOffset.UtcNow - lastReport >= options.Value.ReportInterval)
            {
                var reply = await server.ReportAsync(job.Id, "printing", message, ct);
                lastReport = DateTimeOffset.UtcNow;
                lastMessage = message;

                if (reply.Cancelled)
                {
                    logger.LogInformation("Лист {JobId}: заказ отменён, пока плоттер был занят", job.Id);
                    return false;
                }
            }

            await Task.Delay(CheckInterval, ct);
        }
    }

    private async Task TryReportAsync(Guid jobId, string state, string? message)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await server.ReportAsync(jobId, state, message, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось сообщить серверу о листе {JobId}", jobId);
        }
    }
}
