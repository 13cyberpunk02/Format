namespace Format.Layout.Tests;

public class FormatCatalogTests
{
    [Fact]
    public void Catalog_is_consistent()
    {
        Assert.All(FormatCatalog.All, f => Assert.True(f.ShortSide <= f.LongSide, $"{f.Name}: стороны перепутаны"));
        Assert.Equal(FormatCatalog.All.Count, FormatCatalog.All.Select(f => f.Name).Distinct().Count());
    }

    [Fact]
    public void Office_formats_have_no_plotter_rules()
    {
        Assert.All(FormatCatalog.All.Where(f => f.IsOffice), f =>
        {
            Assert.False(f.AllowDuplicatePair);
            Assert.False(f.AllowNesting);
        });
    }

    [Fact]
    public void Get_ignores_case()
    {
        Assert.Same(FormatCatalog.Get("A4x5"), FormatCatalog.Get("a4X5"));
    }

    [Fact]
    public void Get_throws_for_unknown_name()
    {
        Assert.Throws<KeyNotFoundException>(() => FormatCatalog.Get("B5"));
    }

    [Theory]
    [InlineData(594, 420, "A2")]      // альбомная
    [InlineData(420, 594, "A2")]      // книжная - тот же формат
    [InlineData(420.4, 593.8, "A2")]  // неточные размеры из PDF
    [InlineData(841, 297, "A4x4")]
    [InlineData(1189, 841, "A0")]
    public void Detect_recognizes_format_in_any_orientation(double w, double h, string expected)
    {
        Assert.Equal(expected, FormatCatalog.Detect(w, h)?.Name);
    }

    [Theory]
    [InlineData(500, 500)]   // квадрат - такого формата нет
    [InlineData(420, 540)]   // A2 меньше формата на 54 мм - вне допуска
    [InlineData(250, 350)]   // между A4 и A3 - не похож ни на один
    public void Detect_returns_null_for_unknown_size(double w, double h)
    {
        Assert.Null(FormatCatalog.Detect(w, h));
    }

    [Theory]
    [InlineData(640, 870, "A1")]     // скан A1 с полями
    [InlineData(560, 800, "A1")]     // скан A1, обрезанный
    [InlineData(450, 640, "A2")]
    [InlineData(330, 880, "A4x4")]   // ближе к A4x4, чем к A3x3
    public void Detect_accepts_scans_up_to_50_mm_off_and_picks_nearest(double w, double h, string expected)
    {
        Assert.Equal(expected, FormatCatalog.Detect(w, h)?.Name);
    }

    [Theory]
    [InlineData(222, 310, "A4")]   // в пределах 15 мм
    [InlineData(200, 285, "A4")]
    [InlineData(310, 432, "A3")]
    public void Detect_accepts_office_formats_within_15_mm(double w, double h, string expected)
    {
        Assert.Equal(expected, FormatCatalog.Detect(w, h)?.Name);
    }

    [Theory]
    [InlineData(230, 320)]   // A4 + 20 мм: для офисного принтера это уже слишком
    [InlineData(320, 445)]   // A3 + 23 мм
    public void Detect_rejects_office_formats_beyond_15_mm(double w, double h)
    {
        Assert.Null(FormatCatalog.Detect(w, h));
    }

    [Theory]
    [InlineData(913, 1200, "A0")]   // скан A0 по всей ширине рулона: белые поля вокруг 841×1189
    [InlineData(690, 930, "A1")]    // скан A1 с полями до 100 мм
    [InlineData(510, 680, "A2")]
    public void Detect_accepts_scans_larger_than_format_by_white_margins(double w, double h, string expected)
    {
        Assert.Equal(expected, FormatCatalog.Detect(w, h)?.Name);
    }

    [Fact]
    public void Detect_respects_custom_tolerance()
    {
        Assert.Null(FormatCatalog.Detect(420, 610, toleranceMm: 15, scanOversizeMm: 15));
        Assert.Equal("A2", FormatCatalog.Detect(420, 610, toleranceMm: 20, scanOversizeMm: 20)?.Name);
        Assert.Null(FormatCatalog.Detect(420, 575, toleranceMm: 15));
    }

    [Fact]
    public void DetectFromPoints_recognizes_standard_pdf_A4()
    {
        // Так A4 выглядит в любом PDF: 595 × 842 пункта
        Assert.Equal("A4", FormatCatalog.DetectFromPoints(595, 842)?.Name);
    }
}