namespace Format.Layout;

/// <summary>Результат проверки: либо формат, либо текст ошибки для пользователя.</summary>
public sealed record FormatCheckResult(DrawingFormat? Format, string? Error)
{
    public bool IsValid => Error is null;

    public static FormatCheckResult Ok(DrawingFormat format) => new(format, null);
    public static FormatCheckResult Fail(string error, DrawingFormat? format = null) => new(format, error);
}

public sealed class FormatValidator(PlotterSettings settings)
{
    /// <summary>Можно ли напечатать формат на имеющемся оборудовании.</summary>
    public FormatCheckResult Check(DrawingFormat format)
    {
        // Офисные форматы идут на обычный принтер, рулон их не касается
        if (format.IsOffice)
            return FormatCheckResult.Ok(format);

        if (format.ShortSide > settings.PrintableWidth)
            return FormatCheckResult.Fail(
                Lang.T(
                    $"Формат {format.Name} ({format.ShortSide:0}×{format.LongSide:0} мм) не помещается " +
                    $"на рулон плоттера шириной {settings.RollWidth:0} мм. Плоттер не может его напечатать.",
                    $"The format {format.Name} ({format.ShortSide:0}×{format.LongSide:0} mm) does not fit " +
                    $"on the {settings.RollWidth:0} mm plotter roll. The plotter cannot print it."),
                format);

        return FormatCheckResult.Ok(format);
    }

    /// <summary>
    /// Определить формат по размеру страницы PDF (мм). Лист, который можно напечатать как есть, получает
    /// формат из каталога. Остальные - нестандартный размер или шире рулона - принимаются под своим
    /// размером («913×1200», <see cref="FormatCatalog.IsStandard"/> - false): такой лист печатается только
    /// в размере, выбранном вручную, и вписывается в него. Отказ - только для совсем маленьких страниц.
    /// </summary>
    public FormatCheckResult CheckPageSize(double widthMm, double heightMm)
    {
        var shortSide = Math.Min(widthMm, heightMm);

        var format = FormatCatalog.Detect(
            widthMm, heightMm, settings.FormatTolerance, settings.OfficeFormatTolerance, settings.ScanOversize);

        // Скан с белыми полями может быть шире печатной ширины, но не шире рулона: лист печатается 1:1
        // по центру рулона, и плоттер не допечатывает только края белых полей. Шире рулона - уже нестандартный
        if (format is not null && Check(format).IsValid && (format.IsOffice || shortSide <= settings.RollWidth))
            return FormatCheckResult.Ok(format);

        if (shortSide < PrintSize.MinSideMm)
            return FormatCheckResult.Fail(
                Lang.T(
                    $"Лист {widthMm:0}×{heightMm:0} мм слишком маленький для чертежа: каждая сторона - не меньше {PrintSize.MinSideMm:0} мм.",
                    $"The sheet {widthMm:0}×{heightMm:0} mm is too small for a drawing: each side must be at least {PrintSize.MinSideMm:0} mm."));

        return FormatCheckResult.Ok(PrintSize.Custom(widthMm, heightMm));
    }
}