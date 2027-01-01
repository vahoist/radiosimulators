using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using RadioSimulator.Engine.Labs;

namespace RadioSimulator.Ui.Faq;

/// <param name="Id">The anchor on the page, such as <c>faq#exercises</c>.</param>
public sealed record FaqSection(string Id, IReadOnlyDictionary<string, string> Title, IReadOnlyList<FaqQuestion> Questions);

/// <param name="Answer">The paragraphs of each language.</param>
public sealed record FaqQuestion(string Id, IReadOnlyDictionary<string, string> Question, IReadOnlyDictionary<string, IReadOnlyList<string>> Answer);

/// <summary>Explains how the simulator decides. The texts are in faq.json. Update them together with the behaviour: see CONTRIBUTING.md.</summary>
public static partial class FaqTexts
{
    /// <summary>The limits come from the code, so the answers can't show an old number.</summary>
    private static readonly Dictionary<string, string> Numbers = new()
    {
        ["kmPerWatt"] = Engine.Air.Range.KilometresPerWatt.ToString(CultureInfo.InvariantCulture),
        ["maxDevices"] = Lab.MaxDevices.ToString(CultureInfo.InvariantCulture),
        ["maxRadios"] = Lab.MaxRadios.ToString(CultureInfo.InvariantCulture),
        ["maxRepeaters"] = Lab.MaxRepeaters.ToString(CultureInfo.InvariantCulture),
    };

    public static IReadOnlyList<FaqSection> Sections { get; } = Load();

    /// <summary>Puts in the limits, and the names of buttons and pages for <c>{text:Key}</c>.</summary>
    /// <param name="interfaceText">Gives the interface text with a key.</param>
    public static string Fill(string text, Func<string, string> interfaceText) => Placeholder().Replace(text, match =>
        match.Groups["key"] is { Success: true } key ? interfaceText(key.Value) : Numbers[match.Groups["number"].Value]);

    private static IReadOnlyList<FaqSection> Load()
    {
        using var stream = typeof(FaqTexts).Assembly.GetManifestResourceStream("Faq/faq.json")!;
        using var document = JsonDocument.Parse(stream);
        return [.. document.RootElement.EnumerateArray().Select(section => new FaqSection(
            section.GetProperty("id").GetString()!,
            TextsOf(section.GetProperty("title")),
            [.. section.GetProperty("questions").EnumerateArray().Select(question => new FaqQuestion(
                question.GetProperty("id").GetString()!,
                TextsOf(question.GetProperty("question")),
                question.GetProperty("answer").EnumerateObject().ToDictionary(
                    answer => answer.Name,
                    IReadOnlyList<string> (answer) => [.. answer.Value.EnumerateArray().Select(paragraph => paragraph.GetString()!)])))]))];
    }

    private static Dictionary<string, string> TextsOf(JsonElement texts) =>
        texts.EnumerateObject().ToDictionary(text => text.Name, text => text.Value.GetString()!);

    [GeneratedRegex(@"\{(text:(?<key>\w+)|(?<number>\w+))\}")]
    private static partial Regex Placeholder();
}
