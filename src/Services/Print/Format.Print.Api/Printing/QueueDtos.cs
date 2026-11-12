using Format.Print.Api.Data;

namespace Format.Print.Api.Printing;

/// <summary>
/// Строка общей очереди - то, что о чужом заказе можно показать любому сотруднику:
/// кто, когда и сколько печатает. Названия, файлы и идентификаторы чужих заказов сюда не попадают,
/// поэтому по этим данным заказ нельзя ни открыть, ни отменить.
/// </summary>
public sealed record QueueEntryDto(
    long Number,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    string CreatedByName,
    string CreatedByDepartment,
    bool IsMine,
    /// <summary>Только у своих заказов - чтобы перейти к карточке.</summary>
    Guid? OrderId,
    /// <summary>Только у своих заказов.</summary>
    string? Title,
    /// <summary>Сколько листов рулона этому заказу ещё предстоит напечатать.</summary>
    int PlotterSheetsLeft,
    /// <summary>Сколько документов этому заказу ещё предстоит напечатать на офисном принтере.</summary>
    int OfficeJobsLeft,
    double RollLengthMm)
{
    public static QueueEntryDto From(PrintOrder order, Guid viewerId)
    {
        var isMine = order.CreatedById == viewerId;

        // Пока заказ не отправлен на принтеры, заданий ещё нет - берём оценку из раскладки.
        // Когда отправлен - считаем то, что реально осталось в очередях принтеров.
        var sent = order.Status == OrderStatus.Printing;

        var plotterLeft = sent
            ? order.Jobs.Where(j => j.Printer == "plotter" && j.Status == JobStatus.Pending).Sum(j => j.Copies)
            : order.SheetCount;

        var officeLeft = sent
            ? order.Jobs.Count(j => j.Printer == "office" && j.Status == JobStatus.Pending)
            : order.OfficeJobCount;

        return new QueueEntryDto(
            order.Number,
            order.Status,
            order.CreatedAt,
            order.CreatedByName,
            order.CreatedByDepartment,
            isMine,
            isMine ? order.Id : null,
            isMine ? order.Title : null,
            plotterLeft,
            officeLeft,
            order.TotalRollLengthMm);
    }
}

/// <summary>Все незавершённые заказы в порядке очереди: кто раньше создан, тот раньше печатается.</summary>
public sealed record SharedQueueDto(IReadOnlyList<QueueEntryDto> Orders);
