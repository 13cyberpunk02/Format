namespace Format.Layout.Tests;

public class LangTests
{
    [Theory]
    [InlineData("en", true)]
    [InlineData("en-GB,en;q=0.9", true)]
    [InlineData(" EN", true)]
    [InlineData("ru", false)]
    [InlineData("ru-RU,en;q=0.5", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Language_comes_from_the_first_entry_of_accept_language(string? header, bool english)
    {
        Lang.Use(header);

        Assert.Equal(english ? "en" : "ru", Lang.T("ru", "en"));
    }

    [Fact]
    public void Validator_message_follows_the_language()
    {
        var validator = new FormatValidator(new PlotterSettings());

        Lang.Use("en");
        var english = validator.CheckPageSize(100, 100).Error;
        Lang.Use("ru");
        var russian = validator.CheckPageSize(100, 100).Error;

        Assert.StartsWith("The sheet size 100×100 mm", english);
        Assert.StartsWith("Размер листа 100×100 мм", russian);
    }
}
