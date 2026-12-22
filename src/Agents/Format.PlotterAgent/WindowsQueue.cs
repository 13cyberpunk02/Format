using System.Printing;

namespace Format.PlotterAgent;

/// <summary>Состояние задания в очереди Windows: пока оно там, лист ещё не передан плоттеру.</summary>
public sealed record WindowsJobState(bool Present, string? Message);

public static class WindowsQueue
{
    /// <summary>Найти задание по имени документа и описать, что с ним.</summary>
    public static WindowsJobState GetState(string printerName, string documentName)
    {
        using var server = new LocalPrintServer();
        using var queue = server.GetPrintQueue(printerName);
        queue.Refresh();

        using var jobs = queue.GetPrintJobInfoCollection();
        var job = jobs.FirstOrDefault(j => j.Name == documentName);
        if (job is null)
            return new WindowsJobState(false, null);

        return new WindowsJobState(true, Describe(queue, job));
    }

    /// <summary>Отменить задание в очереди Windows. false - его там уже нет.</summary>
    public static bool Cancel(string printerName, string documentName)
    {
        using var server = new LocalPrintServer(PrintSystemDesiredAccess.AdministrateServer);
        using var queue = server.GetPrintQueue(printerName);

        using var jobs = queue.GetPrintJobInfoCollection();
        var job = jobs.FirstOrDefault(j => j.Name == documentName);
        if (job is null)
            return false;

        job.Cancel();
        return true;
    }

    /// <summary>Код состояния: сайт переводит его на язык интерфейса (раздел cups в frontend/src/app/core/i18n).</summary>
    private static string Describe(PrintQueue queue, PrintSystemJobInfo job)
    {
        if (queue.IsOutOfPaper || job.IsPaperOut) return "media-empty";
        if (queue.IsDoorOpened) return "cover-open";
        if (queue.IsOffline || job.IsOffline) return "offline";
        if (queue.HasPaperProblem) return "media-problem";
        if (queue.NeedUserIntervention || job.IsUserInterventionRequired) return "intervention-required";
        if (queue.IsInError || job.IsInError) return "printer-error";
        if (queue.IsPaused || job.IsPaused) return "paused";
        if (job.IsPrinting) return "job-printing";
        if (job.IsSpooling) return "job-spooling";
        return "job-queued";
    }
}
