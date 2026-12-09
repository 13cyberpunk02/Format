namespace Format.Layout;

/// <summary>
/// Размер печати, выбранный вручную вместо определённого по листу: формат из каталога или свой размер.
/// Чертёж вписывается в него целиком с сохранением пропорций и печатается в той же ориентации,
/// в какой нарисован (книжный остаётся книжным).
/// </summary>
public static class PrintSize
{
    /// <summary>Меньше этого по любой стороне - скорее опечатка, чем чертёж, мм.</summary>
    public const double MinSideMm = 50;

    /// <summary>Самый длинный лист своего размера, мм. Длиннее A1x4 и A3x7 с запасом.</summary>
    public const double MaxLengthMm = 5000;

    /// <summary>
    /// Свой размер как формат: печатается только на плоттере, дубли не клеятся и в nesting не идут.
    /// Название - «600×900», короткая сторона первой.
    /// </summary>
    public static DrawingFormat Custom(double widthMm, double heightMm)
    {
        var shortSide = Math.Round(Math.Min(widthMm, heightMm));
        var longSide = Math.Round(Math.Max(widthMm, heightMm));
        return new DrawingFormat($"{shortSide:0}×{longSide:0}", shortSide, longSide);
    }

    /// <summary>
    /// Формат по сохранённому названию: из каталога или свой размер (тогда размер берётся из widthMm и heightMm).
    /// </summary>
    public static DrawingFormat FromName(string name, double widthMm, double heightMm) =>
        FormatCatalog.All.FirstOrDefault(f => f.Name == name) ?? Custom(widthMm, heightMm);

    /// <summary>
    /// Проверить выбор пользователя. Ничего не выбрано - результат без формата и без ошибки: размер авто.
    /// formatName - формат из каталога; иначе свой размер widthMm × heightMm.
    /// </summary>
    public static FormatCheckResult Resolve(
        string? formatName, double? widthMm, double? heightMm, PlotterSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(formatName))
        {
            var format = FormatCatalog.All.FirstOrDefault(f =>
                string.Equals(f.Name, formatName.Trim(), StringComparison.OrdinalIgnoreCase));

            if (format is null)
                return FormatCheckResult.Fail(Lang.T($"Неизвестный формат печати: {formatName}.", $"Unknown print format: {formatName}."));

            return new FormatValidator(settings).Check(format);
        }

        if (widthMm is null && heightMm is null)
            return new FormatCheckResult(null, null);

        if (widthMm is not { } width || heightMm is not { } height || double.IsNaN(width) || double.IsNaN(height))
            return FormatCheckResult.Fail(Lang.T("Для своего размера печати укажите и ширину, и высоту.", "For a custom print size, give both the width and the height."));

        var custom = Custom(width, height);

        if (custom.ShortSide < MinSideMm)
            return FormatCheckResult.Fail(Lang.T($"Свой размер печати: каждая сторона - не меньше {MinSideMm:0} мм.", $"Custom print size: each side must be at least {MinSideMm:0} mm."));

        if (custom.ShortSide > settings.PrintableWidth)
            return FormatCheckResult.Fail(
                Lang.T(
                    $"Свой размер печати {custom.Name} мм не помещается на рулон: короткая сторона - " +
                    $"не больше {settings.PrintableWidth:0} мм.",
                    $"The custom print size {custom.Name} mm does not fit on the roll: the short side must be " +
                    $"at most {settings.PrintableWidth:0} mm."));

        if (custom.LongSide > MaxLengthMm)
            return FormatCheckResult.Fail(Lang.T($"Свой размер печати: длинная сторона - не больше {MaxLengthMm:0} мм.", $"Custom print size: the long side must be at most {MaxLengthMm:0} mm."));

        return FormatCheckResult.Ok(custom);
    }

    /// <summary>Размер места под чертёж в ориентации самого чертежа: альбомный - длинной стороной по ширине.</summary>
    public static (double Width, double Height) Orient(DrawingFormat target, double drawingWidthMm, double drawingHeightMm) =>
        drawingWidthMm > drawingHeightMm
            ? (target.LongSide, target.ShortSide)
            : (target.ShortSide, target.LongSide);

    /// <summary>Масштаб, с которым чертёж впишется в размер: 0,5 - вдвое меньше.</summary>
    public static double Scale(DrawingFormat target, double drawingWidthMm, double drawingHeightMm) =>
        Math.Min(
            target.ShortSide / Math.Min(drawingWidthMm, drawingHeightMm),
            target.LongSide / Math.Max(drawingWidthMm, drawingHeightMm));
}
