using System.Printing;

namespace Format.PlotterAgent;

/// <summary>
/// Очередь Windows. Задания службы находим по номеру задания, а не по имени документа: драйвер может
/// показать имя по-своему, и тогда лист «пропадал» из очереди сразу после отправки.
/// </summary>
public static class WindowsQueue
{
    /// <summary>Номера всех заданий в очереди принтера.</summary>
    public static HashSet<int> JobIds(string printerName)
    {
        using var server = new LocalPrintServer();
        using var queue = server.GetPrintQueue(printerName);
        queue.Refresh();

        using var jobs = queue.GetPrintJobInfoCollection();
        return jobs.Select(j => j.JobIdentifier).ToHashSet();
    }

    /// <summary>
    /// Задание, которое появилось после снимка <paramref name="before"/>, - только что начатый документ службы.
    /// Если новых несколько, берём самое свежее от имени службы. null - не нашли.
    /// </summary>
    public static (int Id, string Name)? FindNew(string printerName, HashSet<int> before)
    {
        using var server = new LocalPrintServer();
        using var queue = server.GetPrintQueue(printerName);
        queue.Refresh();

        using var jobs = queue.GetPrintJobInfoCollection();
        var fresh = jobs.Where(j => !before.Contains(j.JobIdentifier)).ToList();
        var job = fresh
            .OrderByDescending(j => string.Equals(j.Submitter, Environment.UserName, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(j => j.TimeJobSubmitted)
            .FirstOrDefault();

        return job is null ? null : (job.JobIdentifier, job.Name);
    }

    /// <summary>Что с каждым заданием в очереди: номер → код состояния.</summary>
    public static Dictionary<int, string> Snapshot(string printerName)
    {
        using var server = new LocalPrintServer();
        using var queue = server.GetPrintQueue(printerName);
        queue.Refresh();

        using var jobs = queue.GetPrintJobInfoCollection();
        return jobs.ToDictionary(j => j.JobIdentifier, j => Describe(queue, j));
    }

    /// <summary>Отменить задание в очереди Windows. false - его там уже нет.</summary>
    public static bool Cancel(string printerName, int jobId)
    {
        using var server = new LocalPrintServer(PrintSystemDesiredAccess.AdministrateServer);
        using var queue = server.GetPrintQueue(printerName);

        using var jobs = queue.GetPrintJobInfoCollection();
        var job = jobs.FirstOrDefault(j => j.JobIdentifier == jobId);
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
