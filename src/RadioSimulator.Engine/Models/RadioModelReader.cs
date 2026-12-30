using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Models;

/// <param name="Model">The model, or null when the file has problems.</param>
public sealed record RadioModelResult(RadioModel? Model, IReadOnlyList<ConfigurationProblem> Problems);

/// <summary>Reads a model file and finds everything that is wrong with it.</summary>
public static class RadioModelReader
{
    private const int AnyLength = int.MaxValue;

    public static RadioModelResult Read(string json)
    {
        var (model, problems) = JsonFile.Read(json, RadioModel.FormatVersion, ReadModel, Check);
        return new(model, problems);
    }

    private static RadioModel ReadModel(FieldReader file) => new(
        file.Text("name", AnyLength),
        file.Choice<Maker>("maker"),
        ReadManuals(file),
        file.Has("display")
            ? file.Object("display", display => display.Has("diagonalInches")
                ? new Display(null, display.Number("diagonalInches", 0, 100, step: null), ReadSource(display))
                : new Display(
                    new(display.WholeNumber("widthPixels", 1, 10000), display.WholeNumber("heightPixels", 1, 10000)), null, ReadSource(display)))
            : null,
        RequiredList(file, "controls", control => new Control(
            control.Choice<ControlKind>("kind"), control.OptionalText("label", AnyLength), ReadSource(control))),
        RequiredList(file, "functions", item => new SupportedFunction(
            item.Choice<ButtonFunction>("function"), ReadSource(item))),
        file.Object("limits", limits => new ChannelLimits(
            limits.Object("channels", ReadLimit),
            limits.Object("zones", ReadLimit),
            limits.Object("channelsPerZone", ReadLimit))),
        ReadBands(file),
        file.Has("powerKey")
            ? file.Object("powerKey", key => new PowerKey(key.Choice<ControlKind>("control"), 
                key.Choice<KeyPress>("switchesOn", KeyPress.LongPress), key.Choice<KeyPress>("switchesOff", KeyPress.LongPress), ReadSource(key)))
            : null,
        file.Has("smartKnob")
            ? file.Object("smartKnob", knob => new SmartKnobRule(knob.Choice<KnobPress>("channelsAfter"), ReadSource(knob)))
            : null,
        file.Has("passwordEntry")
            ? file.Object("passwordEntry", entry => new PasswordEntry(
                entry.Choice<PasswordMethod>("method"),
                entry.Choice<AfterWrongPasswords>("afterWrongPasswords"),
                ReadSource(entry)))
            : null,
        RequiredList(file, "parameters", item => new TechnicalParameter(
            item.Choice<Parameter>("parameter"), item.Texts("values"), ReadSource(item))),
        RequiredList(file, "led", rule => new LedRule(
            rule.Choice<LedState>("state"), rule.Choice<LedColor>("color"), rule.Choice<LedPattern>("pattern"), ReadSource(rule))),
        file.Objects("charger", rule => new ChargerRule(
            rule.Choice<ChargerState>("state"), rule.Choice<LedColor>("color"),
            rule.Has("otherColor") ? rule.Choice<LedColor>("otherColor") : null,
            rule.Choice<LedPattern>("pattern"), ReadSource(rule))),
        file.Objects("menu", ReadMenuEntry),
        file.Objects("shortcuts", item => new KeypadShortcut(item.Choice<Shortcut>("shortcut"), ReadSource(item))));

    internal static IReadOnlyList<Manual> ReadManuals(FieldReader file) =>
        RequiredList(file, "manuals", manual => new Manual(
            manual.Text("id", AnyLength), manual.Text("title", AnyLength), manual.Text("link", AnyLength)));

    internal static IReadOnlyList<FrequencyBand> ReadBands(FieldReader file) =>
        RequiredList(file, "bands", band => new FrequencyBand(
            band.Number("minMhz", 1, 1000, step: null),
            band.Number("maxMhz", 1, 1000, step: null),
            band.Number("lowPowerWatts", 0, 100, step: null),
            band.Number("highPowerWatts", 0, 100, step: null),
            band.Numbers("channelSpacingsKhz"),
            ReadSource(band)));

    private static IReadOnlyList<T> RequiredList<T>(FieldReader file, string field, Func<FieldReader, T> read)
    {
        var items = file.Objects(field, read);
        if (!file.Has(field))
        {
            file.Report(field, ProblemKind.Missing);
        }
        return items;
    }

    private static Limit ReadLimit(FieldReader limit) => new(limit.WholeNumber("count", 1, 10000), ReadSource(limit));

    private static MenuEntry ReadMenuEntry(FieldReader entry) => new(
        entry.Choice<MenuItem>("item"), entry.Objects("items", ReadMenuEntry), ReadSource(entry));

    private static Source ReadSource(FieldReader rule) => rule.Object("source", source => new Source(
        source.Text("manual", AnyLength), source.Text("section", AnyLength)));

    private static void Check(RadioModel model, List<ConfigurationProblem> problems)
    {
        FindDuplicates("manuals", "id", model.Manuals.Select(manual => manual.Id));
        FindDuplicates("controls", "kind", model.Controls.Select(control => control.Kind));
        FindDuplicates("functions", "function", model.Functions.Select(item => item.Function));
        FindDuplicates("parameters", "parameter", model.Parameters.Select(item => item.Parameter));
        FindDuplicates("led", "state", model.Led.Select(rule => rule.State));
        FindDuplicates("charger", "state", model.Charger.Select(rule => rule.State));

        var manuals = model.Manuals.Select(manual => manual.Id).ToHashSet();
        foreach (var (source, path) in SourcesOf(model).Where(item => !manuals.Contains(item.Source.Manual)))
        {
            problems.Add(new($"{path}.source.manual", ProblemKind.NotFound, source.Manual));
        }

        void FindDuplicates<T>(string list, string field, IEnumerable<T> values) where T : notnull
        {
            var seen = new HashSet<T>();
            foreach (var (value, index) in values.Select((value, index) => (value, index)).Where(item => !seen.Add(item.value)))
            {
                problems.Add(new($"{list}[{index}].{field}", ProblemKind.Duplicate, value));
            }
        }
    }

    private static IEnumerable<(Source Source, string Path)> SourcesOf(RadioModel model)
    {
        IEnumerable<(Source, string)> single = 
        [
            (model.Limits.Channels.Source, "limits.channels"),
            (model.Limits.Zones.Source, "limits.zones"),
            (model.Limits.ChannelsPerZone.Source, "limits.channelsPerZone"),
        ];
        return single
            .Concat(model.Display is { } display ? [(display.Source, "display")] : [])
            .Concat(model.PowerKey is { } key ? [(key.Source, "powerKey")] : [])
            .Concat(model.SmartKnob is { } knob ? [(knob.Source, "smartKnob")] : [])
            .Concat(model.PasswordEntry is { } entry ? [(entry.Source, "passwordEntry")] : [])
            .Concat(model.Controls.Select((control, index) => (control.Source, $"controls[{index}]")))
            .Concat(model.Functions.Select((item, index) => (item.Source, $"functions[{index}]")))
            .Concat(model.Bands.Select((band, index) => (band.Source, $"bands[{index}]")))
            .Concat(model.Parameters.Select((item, index) => (item.Source, $"parameters[{index}]")))
            .Concat(model.Led.Select((rule, index) => (rule.Source, $"led[{index}]")))
            .Concat(model.Charger.Select((rule, index) => (rule.Source, $"charger[{index}]")))
            .Concat(MenuSources(model.Menu, "menu"))
            .Concat(model.Shortcuts.Select((item, index) => (item.Source, $"shortcuts[{index}]")));
    }

    private static IEnumerable<(Source, string)> MenuSources(IReadOnlyList<MenuEntry> entries, string path) =>
        entries.SelectMany((entry, index) =>
            MenuSources(entry.Items, $"{path}[{index}].items").Prepend((entry.Source, $"{path}[{index}]")));
}
