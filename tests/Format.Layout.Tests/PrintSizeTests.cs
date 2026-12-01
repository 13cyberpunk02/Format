using Format.Layout;

namespace Format.Layout.Tests;

public class PrintSizeTests
{
    private readonly PlotterSettings _settings = new();

    [Fact]
    public void Nothing_chosen_means_auto()
    {
        var check = PrintSize.Resolve(null, null, null, _settings);

        Assert.True(check.IsValid);
        Assert.Null(check.Format);
    }

    [Fact]
    public void Catalog_format_is_found_case_insensitive()
    {
        var check = PrintSize.Resolve("a3", null, null, _settings);

        Assert.True(check.IsValid);
        Assert.Same(FormatCatalog.Get("A3"), check.Format);
    }

    [Theory]
    [InlineData("A5")]
    [InlineData("A0x2")]
    public void Unknown_or_unprintable_format_is_rejected(string name)
    {
        Assert.False(PrintSize.Resolve(name, null, null, _settings).IsValid);
    }

    [Fact]
    public void Custom_size_is_rounded_and_goes_to_plotter()
    {
        var check = PrintSize.Resolve(null, 900.4, 599.6, _settings);

        Assert.True(check.IsValid);
        Assert.Equal("600×900", check.Format!.Name);
        Assert.Equal(600, check.Format.ShortSide);
        Assert.Equal(900, check.Format.LongSide);
        Assert.False(check.Format.IsOffice);
        Assert.False(check.Format.AllowDuplicatePair);
        Assert.False(check.Format.AllowNesting);
    }

    [Theory]
    [InlineData(600.0, null)]
    [InlineData(40.0, 600.0)]
    [InlineData(950.0, 1200.0)]
    [InlineData(600.0, 6000.0)]
    public void Bad_custom_size_is_rejected(double width, double? height)
    {
        Assert.False(PrintSize.Resolve(null, width, height, _settings).IsValid);
    }

    [Fact]
    public void Custom_size_as_wide_as_printable_area_is_accepted()
    {
        Assert.True(PrintSize.Resolve(null, _settings.PrintableWidth, 1000, _settings).IsValid);
    }

    [Fact]
    public void Place_follows_drawing_orientation()
    {
        var a3 = FormatCatalog.Get("A3");

        Assert.Equal((420.0, 297.0), PrintSize.Orient(a3, 841, 594));
        Assert.Equal((297.0, 420.0), PrintSize.Orient(a3, 594, 841));
    }

    [Fact]
    public void Scale_fits_whole_drawing()
    {
        // A1 в A3 - вдвое меньше (A-форматы соотносятся не ровно 2:1, поэтому чуть меньше половины)
        Assert.Equal(420.0 / 841, PrintSize.Scale(FormatCatalog.Get("A3"), 841, 594), precision: 6);

        // Скан 620×880 в A1: 594/620 = 0,958, 841/880 = 0,956 - упирается в длинную сторону
        Assert.Equal(841.0 / 880, PrintSize.Scale(FormatCatalog.Get("A1"), 620, 880), precision: 6);
    }

    [Fact]
    public void Saved_name_gives_back_catalog_or_custom_format()
    {
        Assert.Same(FormatCatalog.Get("A2"), PrintSize.FromName("A2", 594, 420));
        Assert.Equal(PrintSize.Custom(600, 900), PrintSize.FromName("600×900", 900, 600));
    }

    [Fact]
    public void Planner_puts_office_print_size_on_office_printer_and_custom_on_roll()
    {
        var planner = new LayoutPlanner(_settings);
        var toA3 = Guid.NewGuid();
        var custom = Guid.NewGuid();
        var size = PrintSize.Custom(600, 900);

        var plan = planner.Plan(
        [
            new PrintItem(toA3, FormatCatalog.Get("A3"), 2, 420, 297),
            new PrintItem(custom, size, 1, 900, 600),
        ]);

        var office = Assert.Single(plan.OfficeJobs);
        Assert.Equal(toA3, office.DrawingId);
        Assert.Equal("A3", office.Format.Name);

        var placement = Assert.Single(Assert.Single(plan.Sheets).Placements);
        Assert.Equal(custom, placement.DrawingId);
        // 900 мм помещается поперёк рулона - лист повёрнут, по длине уходит 600 мм
        Assert.Equal(900, placement.Width);
        Assert.Equal(600, placement.Height);
    }
}
