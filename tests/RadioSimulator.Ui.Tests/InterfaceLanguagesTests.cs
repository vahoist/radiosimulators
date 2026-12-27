using System.Globalization;
using RadioSimulator.Ui.Localization;

namespace RadioSimulator.Ui.Tests;

public class InterfaceLanguagesTests
{
    [Theory]
    [InlineData("uk", "en-US", "uk")]
    [InlineData(null, "uk-UA", "uk")]
    [InlineData(null, "ru-RU", "ru")]
    [InlineData(null, "pl-PL", "en")]
    [InlineData("xx", "uk-UA", "uk")]
    public void Chooses_saved_then_browser_then_default_language(string? saved, string browser, string expected) =>
        Assert.Equal(expected, InterfaceLanguages.Choose(saved, new CultureInfo(browser)).Name);
}
