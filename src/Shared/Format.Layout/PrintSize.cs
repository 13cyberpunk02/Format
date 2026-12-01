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
                return FormatCheckResult.Fail($"Неизвестный формат печати: {formatName}.");

            return new FormatValidator(settings).Check(format);
        }

        if (widthMm is null && heightMm is null)
            return new FormatCheckResult(null, null);

        if (widthMm is not { } width || heightMm is not { } height || double.IsNaN(width) || double.IsNaN(height))
            return FormatCheckResult.Fail("Для своего размера печати укажите и ширину, и высоту.");

        var custom = Custom(width, height);

        if (custom.ShortSide < MinSideMm)
            return FormatCheckResult.Fail($"Свой размер печати: каждая сторона - не меньше {MinSideMm:0} мм.");

        if (custom.ShortSide > settings.PrintableWidth)
            return FormatCheckResult.Fail(
                $"Свой размер печати {custom.Name} мм не помещается на рулон: короткая сторона - " +
                $"не больше {settings.PrintableWidth:0} мм.");

        if (custom.LongSide > MaxLengthMm)
            return FormatCheckResult.Fail($"Свой размер печати: длинная сторона - не больше {MaxLengthMm:0} мм.");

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
