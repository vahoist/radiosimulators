using System.Globalization;

namespace RadioSimulator.Ui.Localization;

/// <summary>The languages the interface is translated into.</summary>
public static class InterfaceLanguages
{
    public static CultureInfo Default { get; } = new("en");

    public static IReadOnlyList<CultureInfo> All { get; } = [new("uk"), Default, new("ru")];

    /// <summary>Picks the saved language, or else the browser's language, or else the default.</summary>
    public static CultureInfo Choose(string? savedCode, CultureInfo browserCulture) =>
        Find(savedCode) ?? Find(browserCulture.TwoLetterISOLanguageName) ?? Default;

    private static CultureInfo? Find(string? code) =>
        All.FirstOrDefault(language => language.Name == code);
}
