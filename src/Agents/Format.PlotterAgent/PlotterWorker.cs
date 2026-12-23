using Microsoft.Extensions.Options;

namespace Format.PlotterAgent;

/// <summary>
/// Основной цикл: забрать лист с сервера, напечатать через драйвер, дождаться, пока Windows передаст
/// его плоттеру, и сообщить серверу итог. Листы печатаются по одному, в порядке очереди.
/// </summary>
public sealed class PlotterWorker(
    ServerClient server,
    SheetPrinter printer,
    IOptions<AgentOptions> options,
    ILogger<PlotterWorker> logger) : BackgroundService
{
    private static readonly TimeSpan ErrorDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan QueueCheckInterval = TimeSpan.FromSeconds(3);

    private PlotterSnmp? Plotter => string.IsNullOrWhiteSpace(options.Value.PlotterAddress)
        ? null
        : new PlotterSnmp(options.Value.PlotterAddress, options.Value.SnmpCommunity);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var workDirectory = string.IsNullOrWhiteSpace(settings.WorkDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Format", "PlotterAgent")
            : settings.WorkDirectory;
        Directory.CreateDirectory(workDirectory);

        logger.LogInformation("Служба печати плоттера запущена: сервер {Server}, принтер «{Printer}»",
            settings.ServerUrl, settings.PrinterName);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var job = await server.TakeNextAsync(stoppingToken);
                if (job is null)
                {
                    await Task.Delay(settings.PollInterval, stoppingToken);
                    continue;
                }

                await HandleAsync(job, workDirectory, stoppingToken);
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

    private async Task HandleAsync(AgentJob job, string workDirectory, CancellationToken ct)
    {
        var settings = options.Value;
        var path = Path.Combine(workDirectory, $"{job.Id:N}.pdf");

        // Имя в очереди Windows: по нему служба находит своё задание
        var documentName = $"{job.Name} [{job.Id.ToString("N")[..8]}]";

        logger.LogInformation("Лист {JobId}: {Name}", job.Id, job.Name);

        try
        {
            await server.DownloadAsync(job.Id, path, ct);

            // Плоттер ещё печатает что-то другое (например, напрямую из Windows) - ждём, лист пока можно отменить
            if (!await WaitForPlotterReadyAsync(job, ct))
                return;

            var reply = await server.ReportAsync(job.Id, "printing", "agent-sending", ct);
            if (reply.Cancelled)
            {
                logger.LogInformation("Лист {JobId}: заказ отменён до печати", job.Id);
                return;
            }

            printer.Print(path, documentName, job.Copies, job.Monochrome);
            var sentAt = DateTimeOffset.UtcNow;

            if (!await WaitForWindowsQueueAsync(job, documentName, settings, ct))
                return;

            logger.LogInformation("Лист {JobId} передан плоттеру", job.Id);
            await WaitForPlotterAsync(job, sentAt, ct);

            logger.LogInformation("Лист {JobId} напечатан", job.Id);
            await server.ReportAsync(job.Id, "completed", null, ct);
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
            File.Delete(path);
        }
    }

    /// <summary>Ждём, пока Windows передаст задание плоттеру, и пересылаем серверу, что с ним. false - заказ отменили.</summary>
    private async Task<bool> WaitForWindowsQueueAsync(AgentJob job, string documentName, AgentOptions settings, CancellationToken ct)
    {
        var lastReport = DateTimeOffset.MinValue;
        string? lastMessage = null;

        while (true)
        {
            var state = WindowsQueue.GetState(settings.PrinterName, documentName);
            if (!state.Present)
                return true;

            if (state.Message != lastMessage || DateTimeOffset.UtcNow - lastReport >= settings.ReportInterval)
            {
                var reply = await server.ReportAsync(job.Id, "printing", state.Message, ct);
                lastReport = DateTimeOffset.UtcNow;
                lastMessage = state.Message;

                if (reply.Cancelled)
                {
                    var removed = WindowsQueue.Cancel(settings.PrinterName, documentName);
                    logger.LogInformation("Лист {JobId}: заказ отменён, задание в Windows {Result}",
                        job.Id, removed ? "отменено" : "уже ушло на плоттер");
                    return false;
                }
            }

            await Task.Delay(QueueCheckInterval, ct);
        }
    }

    /// <summary>Свободен ли плоттер: не печатает и на экране - обычный текст готовности.</summary>
    private bool IsReady(PlotterState state)
    {
        if (state.Busy)
            return false;

        var texts = options.Value.ReadyDisplay.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return texts.Length == 0 || texts.Any(t => string.Equals(state.Display, t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Перед отправкой: ждём, пока плоттер освободится. false - заказ отменили, пока ждали.</summary>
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

            await Task.Delay(QueueCheckInterval, ct);
        }
    }

    /// <summary>
    /// После передачи плоттеру: ждём, пока он допечатает лист - станет свободным и простоит так IdleConfirm.
    /// Пока ждём, пересылаем на сайт, что написано на экране плоттера («нет бумаги» и т. п.).
    /// </summary>
    private async Task WaitForPlotterAsync(AgentJob job, DateTimeOffset sentAt, CancellationToken ct)
    {
        var plotter = Plotter;
        if (plotter is null)
            return;

        var settings = options.Value;
        var sawBusy = false;
        DateTimeOffset? readySince = null;
        var silentSince = (DateTimeOffset?)null;
        var lastReport = DateTimeOffset.MinValue;
        string? lastMessage = null;
        var cancelled = false;

        while (true)
        {
            var now = DateTimeOffset.UtcNow;
            var state = await plotter.GetStateAsync(ct);

            if (state is null)
            {
                // Не отвечает минуту - не держим очередь: считаем лист вышедшим
                silentSince ??= now;
                if (now - silentSince > TimeSpan.FromMinutes(1))
                {
                    logger.LogWarning("Плоттер не отвечает по SNMP, лист {JobId} считаем напечатанным", job.Id);
                    return;
                }
            }
            else
            {
                silentSince = null;

                if (IsReady(state))
                {
                    readySince ??= now;
                    if (now - readySince >= settings.IdleConfirm && (sawBusy || now - sentAt >= settings.StartTimeout))
                        return;
                }
                else
                {
                    sawBusy = true;
                    readySince = null;
                }

                var message = IsReady(state) ? "plotter-finishing" : state.Display ?? "job-printing";
                if (!cancelled && (message != lastMessage || now - lastReport >= settings.ReportInterval))
                {
                    var reply = await server.ReportAsync(job.Id, "printing", message, ct);
                    lastReport = now;
                    lastMessage = message;

                    if (reply.Cancelled)
                    {
                        // Лист уже в плоттере: остановить его можно только кнопкой на самом плоттере.
                        // Ждём дальше, чтобы следующий лист не ушёл, пока этот печатается.
                        logger.LogInformation("Лист {JobId}: заказ отменён, но лист уже в плоттере", job.Id);
                        cancelled = true;
                    }
                }
            }

            await Task.Delay(QueueCheckInterval, ct);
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
