using System.Text.Json.Nodes;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Programming;

/// <summary>
/// The sets and fields of the programming window, for one kind of device. They come from a data file. The names for Motorola
/// devices are those of CPS 2.0, and the section numbers are from its help, MN006055A01-AB. Hytera's program has no public
/// manual. So the names for its radios come from the user manuals, and the others are usual words of radio technology.
/// </summary>
/// <param name="EmptyJson">The smallest correct configuration.</param>
public sealed record SettingsForm(string EmptyJson, IReadOnlyList<SettingsSet> Sets)
{
    private const int FormatVersion = 1;

    public static SettingsForm Radio { get; } = Load("radio-form.json");

    public static SettingsForm HyteraRadio { get; } = Load("hytera-radio-form.json");

    public static SettingsForm Repeater { get; } = Load("repeater-form.json");

    public static SettingsForm Of(RadioModel model) => model switch
    {
        { Maker: Maker.Hytera } => HyteraRadio,
        _ => Radio,
    };

    public SettingsSet SetOf(string itemPath) => Sets.Single(set => set.Path == SettingsPath.PatternOf(itemPath));

    /// <summary>What a device uses when its file has no value.</summary>
    /// <param name="pattern">A path with <c>[]</c> in place of every number.</param>
    internal JsonNode? DefaultOf(string pattern) =>
        Sets.SelectMany(set => set.Fields.Where(field => SettingsPath.Join(set.Path, field.Path) == pattern)).FirstOrDefault()?.Default;

    private static SettingsForm Load(string file)
    {
        using var stream = typeof(SettingsForm).Assembly.GetManifestResourceStream($"Programming/{file}")!;
        using var reader = new StreamReader(stream);
        var (form, problems) = JsonFile.Read(reader.ReadToEnd(), FormatVersion, ReadForm, (_, _) => { });
        return form ?? throw new InvalidDataException($"{file}: {problems[0].Path} {problems[0].Kind}");
    }

    private static SettingsForm ReadForm(FieldReader file) => new(
        file.NestedJson("empty")!,
        file.Objects("sets", set => new SettingsSet(
            set.Text("path", int.MaxValue),
            set.Text("name", int.MaxValue),
            set.OptionalText("itemName", int.MaxValue),
            set.Has("new") ? set.NestedJson("new") : null,
            set.Has("maxItems") ? set.WholeNumber("maxItems", 1, int.MaxValue) : null,
            set.YesOrNo("needsMenu", false),
            ReadConditions(set),
            set.Objects("fields", ReadField))));

    private static SettingsField ReadField(FieldReader field) => new(
        field.Text("path", int.MaxValue),
        field.Text("label", int.MaxValue),
        field.Choice<SettingsKind>("kind"),
        field.OptionalText("section", int.MaxValue),
        field.YesOrNo("required", false),
        Value(field, "default"),
        Value(field, "initial"),
        Value(field, "value"),
        Number(field, "min"),
        Number(field, "max"),
        Number(field, "step"),
        field.Has("maxLength") ? field.WholeNumber("maxLength", 1, int.MaxValue) : null,
        field.OptionalText("refersTo", int.MaxValue),
        field.Objects("choices", choice => new SettingsChoice(
            Value(choice, "value")!, choice.Text("label", int.MaxValue), ReadConditions(choice))),
        ReadConditions(field));

    private static IReadOnlyList<SettingsCondition> ReadConditions(FieldReader item) =>
        item.Objects("when", when => new SettingsCondition(
            when.Text("field", int.MaxValue), [.. Value(when, "is")!.AsArray().Select(value => value!)]));

    private static JsonNode? Value(FieldReader item, string field) => item.Has(field) ? JsonNode.Parse(item.NestedJson(field)!) : null;

    private static decimal? Number(FieldReader item, string field) =>
        item.Has(field) ? item.Number(field, decimal.MinValue, decimal.MaxValue, step: null) : null;
}

/// <param name="Path">Where the settings are. <c>[]</c> stands for every item of a list, as in <c>zones[].channels[]</c>.</param>
/// <param name="ItemName">The name of a new item, with <c>{0}</c> for its number. Null when the set isn't a list.</param>
/// <param name="NewItemJson">A new item of the list.</param>
/// <param name="NeedsMenu">Only radios with a menu have this set.</param>
public sealed record SettingsSet(
    string Path,
    string Name,
    string? ItemName,
    string? NewItemJson,
    int? MaxItems,
    bool NeedsMenu,
    IReadOnlyList<SettingsCondition> When,
    IReadOnlyList<SettingsField> Fields)
{
    public bool IsList => ItemName is not null;
}

/// <param name="Path">Where the value is inside the item.</param>
/// <param name="Label">The name of the field. For a button, <c>{0}</c> stands for its name in the manual of the radio.</param>
/// <param name="Default">What the radio uses when the file has no value.</param>
/// <param name="Initial">What a required field gets when it appears.</param>
/// <param name="FixedValue">The only value that the simulator supports.</param>
/// <param name="RefersTo">The list whose names this field uses.</param>
/// <param name="Choices">A number can also have choices, which are words that it accepts.</param>
public sealed record SettingsField(
    string Path,
    string Label,
    SettingsKind Kind,
    string? Section,
    bool IsRequired,
    JsonNode? Default,
    JsonNode? Initial,
    JsonNode? FixedValue,
    decimal? Min,
    decimal? Max,
    decimal? Step,
    int? MaxLength,
    string? RefersTo,
    IReadOnlyList<SettingsChoice> Choices,
    IReadOnlyList<SettingsCondition> When)
{
    /// <summary>
    /// Whether a radio model has this setting. A button that it doesn't have can't be programmed, and neither can the long
    /// press of the power key. Not every radio has a password.
    /// </summary>
    public bool IsFor(RadioModel model) =>
        Kind != SettingsKind.ButtonFunction ? Path != "password" || model.PasswordEntry is not null
        : model.Controls.Any(control => FieldReader.NameOf(control.Kind) == Path[..Path.IndexOf('.')]
            && !(control.Kind == model.PowerKey?.Control && Path.EndsWith(".longPress", StringComparison.Ordinal)));

    /// <summary>The name of the field for a radio model.</summary>
    public string LabelFor(RadioModel? model)
    {
        if (Kind != SettingsKind.ButtonFunction)
        {
            return Label;
        }
        var control = model?.Controls.FirstOrDefault(control => FieldReader.NameOf(control.Kind) == Path[..Path.IndexOf('.')]);
        return Label.Replace("{0}", control?.Label ?? control?.Kind.ToString() ?? Path[..Path.IndexOf('.')], StringComparison.Ordinal);
    }

    /// <summary>What a button of a radio model can do.</summary>
    /// <param name="label">Names a function.</param>
    public static IReadOnlyList<SettingsChoice> FunctionsOf(RadioModel model, Func<ButtonFunction, string> label) =>
        [.. model.Functions.Select(item => item.Function).Prepend(ButtonFunction.Unassigned).Distinct()
            .Select(function => new SettingsChoice(JsonValue.Create(FieldReader.NameOf(function)), label(function), []))];
}

public enum SettingsKind
{
    Text,
    Number,
    YesNo,
    Choice,

    /// <summary>A choice that also depends on what the radio model supports.</summary>
    ButtonFunction,

    /// <summary>Any number of the choices.</summary>
    Flags,

    /// <summary>The name of one item of a list, or none.</summary>
    Reference,

    /// <summary>The names of group contacts.</summary>
    Groups,

    /// <summary>Channels, each with its zone.</summary>
    Channels,

    /// <summary>A value that can't be changed.</summary>
    Fixed,
}

public sealed record SettingsChoice(JsonNode Value, string Label, IReadOnlyList<SettingsCondition> When);

/// <param name="Field">A field of the same item. After a slash, it is a path from the start of the file.</param>
public sealed record SettingsCondition(string Field, IReadOnlyList<JsonNode> Values);
