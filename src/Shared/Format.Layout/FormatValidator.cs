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

    /// <summary>Определить формат по размеру страницы PDF (мм) и сразу проверить его.</summary>
    public FormatCheckResult CheckPageSize(double widthMm, double heightMm)
    {
        var format = FormatCatalog.Detect(
            widthMm, heightMm, settings.FormatTolerance, settings.OfficeFormatTolerance);

        if (format is null)
            return FormatCheckResult.Fail(
                Lang.T($"Размер листа {widthMm:0}×{heightMm:0} мм не соответствует ни одному поддерживаемому формату.", $"The sheet size {widthMm:0}×{heightMm:0} mm does not match any supported format."));

        var check = Check(format);
        if (!check.IsValid || format.IsOffice)
            return check;

        // Формат подходит, но сам лист (например, скан с полями) может оказаться шире рулона
        var shortSide = Math.Min(widthMm, heightMm);
        if (shortSide > settings.PrintableWidth)
            return FormatCheckResult.Fail(
                Lang.T(
                    $"Лист {widthMm:0}×{heightMm:0} мм похож на {format.Name}, но его короткая сторона больше " +
                    $"печатной ширины рулона ({settings.PrintableWidth:0} мм). Плоттер не может его напечатать.",
                    $"The sheet {widthMm:0}×{heightMm:0} mm looks like {format.Name}, but its short side is wider " +
                    $"than the printable roll width ({settings.PrintableWidth:0} mm). The plotter cannot print it."),
                format);

        return check;
    }
}