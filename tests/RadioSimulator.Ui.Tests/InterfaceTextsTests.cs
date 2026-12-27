using System.Collections;
using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using RadioSimulator.Ui.Localization;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Tests;

public partial class InterfaceTextsTests
{
    private static readonly Dictionary<string, string> DefaultTexts = Load(CultureInfo.InvariantCulture);

    public static TheoryData<string> Translations =>
        new(InterfaceLanguages.All.Where(language => !language.Equals(InterfaceLanguages.Default)).Select(language => language.Name));

    [Theory]
    [MemberData(nameof(Translations))]
    public void Every_text_is_translated(string language)
    {
        var translation = Load(new CultureInfo(language));

        Assert.Equal(DefaultTexts.Keys.Order(), translation.Keys.Order());
        Assert.All(translation, text => Assert.False(string.IsNullOrWhiteSpace(text.Value), $"{text.Key} is empty"));
    }

    [Theory]
    [MemberData(nameof(Translations))]
    public void Translations_keep_the_same_placeholders(string language)
    {
        var translation = Load(new CultureInfo(language));

        Assert.All(DefaultTexts, text => Assert.Equal(Placeholders(text.Value), Placeholders(translation[text.Key])));
    }

    [Fact]
    public void Screens_use_exactly_the_texts_that_exist()
    {
        var used = Directory.EnumerateFiles(UiSourceFolder(), "*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".razor") || file.EndsWith(".cs"))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(file => TextUse().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups["key"].Value)
            .Distinct();

        Assert.Equal(DefaultTexts.Keys.Order(), used.Order());
    }

    private static Dictionary<string, string> Load(CultureInfo culture)
    {
        var texts = new ResourceManager(typeof(InterfaceTexts))
            .GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        Assert.NotNull(texts);

        return texts.Cast<DictionaryEntry>().ToDictionary(text => (string)text.Key, text => (string)text.Value!);
    }

    private static IEnumerable<string> Placeholders(string text) =>
        Placeholder().Matches(text).Select(match => match.Value).Order();

    private static string UiSourceFolder([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src", "RadioSimulator.Ui");

    [GeneratedRegex("""[Tt]exts\["(?<key>\w+)""")]
    private static partial Regex TextUse();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Placeholder();
}
