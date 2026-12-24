namespace Format.Layout;

public sealed record PlotterSettings
{
    /// <summary>Ширина рулона, мм.</summary>
    public double RollWidth { get; init; } = 914;

    /// <summary>Непечатаемое поле плоттера с каждого края по ширине рулона, мм.</summary>
    public double SideMargin { get; init; } = 3;
    
    /// <summary>Зазор между двумя чертежами на одном листе (под рез), мм.</summary>
    public double Gap { get; init; } = 0;

    /// <summary>Насколько лист может отличаться от формата по каждой стороне, чтобы его приняли, мм.</summary>
    public double FormatTolerance { get; init; } = FormatCatalog.DefaultToleranceMm;

    /// <summary>Насколько скан для плоттера может быть больше формата (белые поля сканера), мм.</summary>
    public double ScanOversize { get; init; } = FormatCatalog.DefaultScanOversizeMm;

    /// <summary>То же для A4 и A3, которые печатает офисный принтер, мм.</summary>
    public double OfficeFormatTolerance { get; init; } = FormatCatalog.DefaultOfficeToleranceMm;

    /// <summary>Клеить дубли, только если пара тратит меньше рулона, чем две копии по отдельности.</summary>
    public bool PairOnlyIfSaves { get; init; } = false;

    /// <summary>Ширина, на которой плоттер реально может печатать.</summary>
    public double PrintableWidth => RollWidth - 2 * SideMargin;
    
    /// <summary>Запас по длине куска перед чертежом (передний край), мм.</summary>
    public double LeadMargin { get; init; } = 0;

    /// <summary>Запас по длине куска после чертежа (задний край), мм.</summary>
    public double TrailMargin { get; init; } = 0;
}