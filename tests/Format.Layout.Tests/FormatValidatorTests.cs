namespace Format.Layout.Tests;

public class FormatValidatorTests
{
    private readonly FormatValidator _validator = new(new PlotterSettings());

    [Fact]
    public void A0x2_is_rejected_with_clear_message()
    {
        var result = _validator.Check(FormatCatalog.Get("A0x2"));

        Assert.False(result.IsValid);
        Assert.Equal("A0x2", result.Format?.Name);
        Assert.Contains("не может", result.Error);
    }

    [Fact]
    public void All_other_formats_are_printable()
    {
        var printable = FormatCatalog.All.Where(f => f.Name != "A0x2");

        Assert.All(printable, f => Assert.True(_validator.Check(f).IsValid, f.Name));
    }

    [Fact]
    public void CheckPageSize_accepts_unknown_size_as_nonstandard()
    {
        var result = _validator.CheckPageSize(500, 500);

        Assert.True(result.IsValid);
        Assert.Equal("500×500", result.Format?.Name);
        Assert.False(FormatCatalog.IsStandard(result.Format!.Name));
    }

    [Fact]
    public void CheckPageSize_rejects_tiny_page()
    {
        var result = _validator.CheckPageSize(30, 40);

        Assert.False(result.IsValid);
        Assert.Contains("слишком маленький", result.Error);
    }

    [Fact]
    public void CheckPageSize_accepts_known_format()
    {
        var result = _validator.CheckPageSize(594, 420);

        Assert.True(result.IsValid);
        Assert.Equal("A2", result.Format?.Name);
    }

    [Fact]
    public void CheckPageSize_accepts_scan_with_large_deviation()
    {
        var result = _validator.CheckPageSize(640, 870);

        Assert.True(result.IsValid);
        Assert.Equal("A1", result.Format?.Name);
    }

    [Fact]
    public void CheckPageSize_makes_scan_wider_than_roll_nonstandard()
    {
        // При обычном допуске 50 мм такого не бывает (841 + 50 < 908), но допуск настраивается.
        // Похож на A0 (841×1189), а короткая сторона 915 мм не помещается в печатные 908 мм
        var loose = new FormatValidator(new PlotterSettings { FormatTolerance = 80 });
        var result = loose.CheckPageSize(915, 1230);

        // Как есть не напечатать - принимается под своим размером, печать только с выбранным размером
        Assert.True(result.IsValid);
        Assert.Equal("915×1230", result.Format?.Name);
    }

    [Fact]
    public void CheckPageSize_uses_tolerance_from_settings()
    {
        var strict = new FormatValidator(new PlotterSettings { FormatTolerance = 15 });

        // Меньше формата: при допуске 15 мм лист 560×820 уже не A1
        Assert.Equal("560×820", strict.CheckPageSize(560, 820).Format?.Name);
    }

    [Fact]
    public void Scan_of_A0_with_white_margins_is_A0()
    {
        // Сканер взял всю ширину рулона: вокруг A0 (841×1189) белые поля
        var result = _validator.CheckPageSize(913, 1200);

        Assert.True(result.IsValid);
        Assert.Equal("A0", result.Format?.Name);
    }

    [Fact]
    public void Scan_margins_do_not_turn_A1_into_A0()
    {
        Assert.Equal("A1", _validator.CheckPageSize(680, 930).Format?.Name);
        Assert.Equal("A0", _validator.CheckPageSize(800, 1150).Format?.Name);
    }

    [Fact]
    public void Scan_wider_than_roll_is_nonstandard()
    {
        Assert.Equal("920×1210", _validator.CheckPageSize(920, 1210).Format?.Name);
    }

    [Fact]
    public void Wider_roll_makes_A0x2_printable()
    {
        var wide = new FormatValidator(new PlotterSettings { RollWidth = 1270 });

        Assert.True(wide.Check(FormatCatalog.Get("A0x2")).IsValid);
    }
}