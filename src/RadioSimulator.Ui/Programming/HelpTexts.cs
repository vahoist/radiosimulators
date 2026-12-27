using System.Globalization;
using System.Text.Json;
using RadioSimulator.Engine.Programming;

namespace RadioSimulator.Ui.Programming;

/// <summary>Explains every field of the programming window, in our own words and in each interface language.</summary>
public static class HelpTexts
{
    private static readonly Dictionary<string, Dictionary<string, string>> Texts = Load();

    public static IEnumerable<string> Keys => Texts.Keys;

    public static string Of(SettingsForm form, SettingsSet set, SettingsField field, CultureInfo culture) =>
        Texts[KeyOf(form, set, field)][culture.TwoLetterISOLanguageName];

    public static string KeyOf(SettingsForm form, SettingsSet set, SettingsField field)
    {
        // All buttons share two texts.
        var path = field.Kind == SettingsKind.ButtonFunction ? field.Path[(field.Path.IndexOf('.') + 1)..] : field.Path;
        var key = $"{set.Path}.{path}";
        // The TETRA form has its own text only where the setting means something else.
        return form == SettingsForm.Repeater ? $"repeater:{key}"
            : form == SettingsForm.BaseStation ? $"baseStation:{key}"
            : form == SettingsForm.TetraRadio && Texts.ContainsKey($"tetra:{key}") ? $"tetra:{key}"
            : key;
    }

    private static Dictionary<string, Dictionary<string, string>> Load()
    {
        using var stream = typeof(HelpTexts).Assembly.GetManifestResourceStream("Programming/help.json")!;
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject().ToDictionary(
            field => field.Name,
            field => field.Value.EnumerateObject().ToDictionary(text => text.Name, text => text.Value.GetString()!));
    }
}
