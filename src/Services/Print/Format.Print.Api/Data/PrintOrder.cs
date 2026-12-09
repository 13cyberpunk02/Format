using Format.Layout;

namespace Format.Print.Api.Data;

public enum OrderStatus
{
    Queued,
    Processing,
    Printing,
    Completed,
    Failed,
    Cancelled,
}

public sealed class PrintOrder
{
    public Guid Id { get; init; }

    public OrderStatus Status { get; set; }

    public Guid CreatedById { get; init; }
    public required string CreatedByName { get; init; }
    
    /// <summary>Порядковый номер для людей: «ПЧ-1001». Выдаёт база при сохранении.</summary>
    public long Number { get; init; }

    /// <summary>Название заказа. Если пользователь не указал - по имени первого файла.</summary>
    public required string Title { get; set; }

    public string CreatedByDepartment { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    
    /// <summary>Перфорировать листы A4 на офисном принтере.</summary>
    public bool Punch { get; init; }

    /// <summary>Печатать всё чёрно-белым. false - цветные листы в цвете, остальные чёрно-белыми.</summary>
    public bool Monochrome { get; init; }

    /// <summary>Оценка по раскладке в момент заказа - для списка заказов.</summary>
    public double TotalRollLengthMm { get; init; }
    public int SheetCount { get; init; }
    public int OfficeJobCount { get; init; }

    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>Причина ошибки для пользователя, если статус Failed.</summary>
    public string? Error { get; set; }

    public List<PrintOrderItem> Items { get; init; } = [];
    public List<PrintJob> Jobs { get; init; } = [];
}

public sealed class PrintOrderItem
{
    public Guid Id { get; init; }
    public Guid OrderId { get; init; }

    /// <summary>Порядок строк, как их выбрал пользователь.</summary>
    public int Position { get; init; }

    public Guid DrawingId { get; init; }

    // Копия сведений о чертеже на момент заказа: чертёж могут удалить, а история заказа должна остаться
    public required string FileName { get; init; }
    public int PageNumber { get; init; }
    public required string Format { get; init; }

    /// <summary>
    /// Настоящий размер страницы, мм: по нему отводится место на рулоне.
    /// У заказов, созданных до появления этих полей, пусто - тогда берётся размер формата.
    /// </summary>
    public double? WidthMm { get; init; }
    public double? HeightMm { get; init; }

    /// <summary>
    /// Размер печати, выбранный вручную: формат из каталога («A3») или свой размер («600×900»).
    /// Пусто - печать в размере листа, как определил сервис. Чертёж вписывается в этот размер.
    /// </summary>
    public string? PrintFormat { get; init; }

    /// <summary>Размер места под чертёж при ручном размере печати, мм, в ориентации чертежа.</summary>
    public double? PrintWidthMm { get; init; }
    public double? PrintHeightMm { get; init; }

    public int Copies { get; init; }

    /// <summary>Формат, по которому лист раскладывается и отправляется на принтер: выбранный вручную или определённый.</summary>
    public DrawingFormat PrintedFormat() =>
        PrintFormat is not null && PrintWidthMm is { } width && PrintHeightMm is { } height
            ? PrintSize.FromName(PrintFormat, width, height)
            : FormatCatalog.Get(Format);
}