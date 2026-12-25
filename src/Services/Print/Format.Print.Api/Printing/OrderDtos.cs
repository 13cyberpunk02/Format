using Format.Print.Api.Data;

namespace Format.Print.Api.Printing;

/// <summary>Строка заказа. PrintFormat - размер печати, выбранный вручную («A3», «600×900»), или null - как лист.</summary>
public sealed record OrderItemDto(
    Guid DrawingId, string FileName, int PageNumber, string Format, string? PrintFormat, int Copies);

public sealed record OrderDto(
    Guid Id,
    long Number,
    string Title,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    Guid CreatedById,
    string CreatedByName,
    string CreatedByDepartment,
    double TotalRollLengthMm,
    int SheetCount,
    int OfficeJobCount,
    bool Punch,
    bool Monochrome,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? Error,
    IReadOnlyList<OrderItemDto> Items,
    IReadOnlyList<JobDto> Jobs)
{
    /// <summary>Состояния от службы ПК, при которых лист ещё ждёт в очереди Windows, а не печатается.</summary>
    private static readonly HashSet<string> AgentWaitingStates = ["agent-sending", "job-queued", "job-spooling", "plotter-busy"];

    public static OrderDto From(PrintOrder o) => new(
        o.Id, o.Number, o.Title, o.Status, o.CreatedAt, o.CreatedById, o.CreatedByName, o.CreatedByDepartment,
        o.TotalRollLengthMm, o.SheetCount, o.OfficeJobCount, o.Punch, o.Monochrome,
        o.StartedAt, o.CompletedAt, o.Error,
        [
            .. o.Items
                .OrderBy(i => i.Position)
                .Select(i => new OrderItemDto(i.DrawingId, i.FileName, i.PageNumber, i.Format, i.PrintFormat, i.Copies))
        ],
        [
            .. o.Jobs
                .OrderBy(j => j.CreatedAt)
                .Select(j => new JobDto(j.CupsJobId, j.Printer, j.Description, j.Copies, j.Status, j.CreatedAt,
                    j.CompletedAt, j.StateMessage, j.Error,
                    // Лист для ПК плоттера - на принтере, когда служба его забрала и он не ждёт в очереди Windows;
                    // задание CUPS - сразу
                    OnPrinter: j.Status == JobStatus.Pending
                        && (!j.IsAgentJob || (j.AgentTakenAt != null && !AgentWaitingStates.Contains(j.StateMessage ?? "")))))
        ]);
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed record JobDto(
    int CupsJobId,
    string Printer,
    string Description,
    int Copies,
    JobStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    /// <summary>Что сейчас с незавершённым заданием: код («agent-waiting») или текст с экрана плоттера.</summary>
    string? StateMessage,
    string? Error,
    /// <summary>Задание уже у принтера (печатается или следующее на очереди), а не ждёт отправки.</summary>
    bool OnPrinter);