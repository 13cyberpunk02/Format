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

            var reply = await server.ReportAsync(job.Id, "printing", "agent-sending", ct);
            if (reply.Cancelled)
            {
                logger.LogInformation("Лист {JobId}: заказ отменён до печати", job.Id);
                return;
            }

            printer.Print(path, documentName, job.Copies, job.Monochrome);

            await WaitForWindowsQueueAsync(job, documentName, settings, ct);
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

    /// <summary>Ждём, пока Windows передаст задание плоттеру, и пересылаем серверу, что с ним.</summary>
    private async Task WaitForWindowsQueueAsync(AgentJob job, string documentName, AgentOptions settings, CancellationToken ct)
    {
        var lastReport = DateTimeOffset.MinValue;
        string? lastMessage = null;

        while (true)
        {
            var state = WindowsQueue.GetState(settings.PrinterName, documentName);
            if (!state.Present)
            {
                logger.LogInformation("Лист {JobId} передан плоттеру", job.Id);
                await server.ReportAsync(job.Id, "completed", null, ct);
                return;
            }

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
                    return;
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
