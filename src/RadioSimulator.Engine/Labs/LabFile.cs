using System.Text.Json;
using System.Text.Json.Nodes;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Programming;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Labs;

/// <summary>A saved lab. The format is in docs/lab-format.md.</summary>
public sealed record LabFile(IReadOnlyList<SavedRadio> Radios, IReadOnlyList<SavedRepeater> Repeaters)
{
    /// <summary>The names of saved devices that this version no longer has. The lab opens without them.</summary>
    public IReadOnlyList<string> RemovedDevices { get; private init; } = [];

    /// <summary>The task that comes with the lab, with the results of the student, or null.</summary>
    public Exercise? Exercise { get; private init; }

    public const string Extension = ".trbosim";
    public const int MaxNameLength = 24;
    private const int FormatVersion = 1;

    /// <summary>In version 1 of the samples, all digital direct channels had one frequency, so radios on different channels heard each other.</summary>
    private const int SamplesVersion = 2;

    private const decimal SharedFrequency = 446.025m;

    private static readonly Dictionary<string, decimal> OwnFrequencies = new()
    {
        ["Group A"] = 446.05m, ["Everyone"] = 446.075m, ["Student 1"] = 446.125m, ["Student 2"] = 446.125m,
    };

    /// <summary>All radios and repeaters, for texts and checks.</summary>
    public IReadOnlyList<LabFileDevice> Devices =>
    [
        .. Radios.Select(radio => new LabFileDevice(radio.Key ?? "", radio.Codeplug.Configuration.General.RadioAlias, radio.Model.Name, radio.Model, SettingsForm.Of(radio.Model), radio.Codeplug.Json)),
        .. Repeaters.Select(repeater => new LabFileDevice(repeater.Key ?? "", repeater.Name, repeater.Model.Name, null, SettingsForm.Repeater, repeater.Codeplug.Json)),
    ];

    /// <summary>The same devices with another exercise, or without one.</summary>
    public LabFile With(Exercise? exercise) => this with { Exercise = exercise, RemovedDevices = [] };

    /// <summary>Gives a key to every device that has none.</summary>
    /// <param name="previous">A lab that this one replaces. A device with the same name gets the same key, so its checks go on.</param>
    internal LabFile WithKeys(LabFile? previous)
    {
        var used = Devices.Select(device => device.Key).Where(key => key.Length > 0).ToHashSet();
        return this with
        {
            Radios = [.. Radios.Select(radio => radio.Key is null ? radio with { Key = NewKey(radio.Codeplug.Configuration.General.RadioAlias, "radio") } : radio)],
            Repeaters = [.. Repeaters.Select(repeater => repeater.Key is null ? repeater with { Key = NewKey(repeater.Name, "repeater") } : repeater)],
        };

        string NewKey(string name, string kind)
        {
            var known = previous?.Devices.Where(device => device.Name == name && (device.Model is null) == (kind == "repeater")).Select(device => device.Key) ?? [];
            return known.Concat(Enumerable.Range(1, int.MaxValue).Select(number => $"{kind}-{number}")).First(used.Add);
        }
    }

    public static LabFile Of(Lab lab) => new(
        [.. lab.Devices.OfType<LabRadio>().Select(SavedRadio.Of)],
        [.. lab.Devices.OfType<LabRepeater>().Select(repeater => new SavedRepeater(
            repeater.Name, repeater.Repeater.Model, repeater.Position,
            repeater.IsOnMap ? repeater.Repeater.State != RepeaterState.Off : repeater.WasOn, repeater.Codeplug, repeater.IsOnMap, repeater.Key))])
    { Exercise = lab.Exercise };

    /// <returns>The lab, or null when the text has problems.</returns>
    public static (LabFile? File, IReadOnlyList<ConfigurationProblem> Problems) Read(string json) =>
        JsonFile.Read(json, FormatVersion, ReadLab, (_, _) => { });

    public string ToJson()
    {
        var json = new JsonObject
        {
            ["formatVersion"] = FormatVersion,
            ["samplesVersion"] = SamplesVersion,
            ["radios"] = new JsonArray([.. Radios.Select(WriteRadio)]),
            ["repeaters"] = new JsonArray([.. Repeaters.Select(repeater => WithPlace(repeater.IsOnMap, repeater.Key, new()
            {
                ["name"] = repeater.Name,
                ["model"] = repeater.Model.Name,
                ["x"] = repeater.Position.X,
                ["y"] = repeater.Position.Y,
                ["isOn"] = repeater.IsOn,
                ["configuration"] = ParseConfiguration(repeater.Codeplug.Json),
            }))]),
        };
        if (Exercise is not null)
        {
            json["exercise"] = Exercise.ToJson();
        }
        // The texts of an exercise stay readable for a teacher who edits the file.
        return json.ToJsonString(new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    private static JsonObject WriteRadio(SavedRadio radio)
    {
        var json = new JsonObject
        {
            // Not read. Older versions of the simulator need it.
            ["name"] = radio.Codeplug.Configuration.General.RadioAlias,
            ["model"] = radio.Model.Name,
            ["x"] = radio.Position.X,
            ["y"] = radio.Position.Y,
            ["volume"] = radio.Volume,
            ["zone"] = radio.ZoneIndex + 1,
            ["channel"] = radio.ChannelPosition,
            ["configuration"] = ParseConfiguration(radio.Codeplug.Json),
        };
        if (radio.Model.PowerKey is not null)
        {
            json["isOn"] = radio.IsOn;
        }
        return WithPlace(radio.IsOnMap, radio.Key, json);
    }

    private static JsonObject WithPlace(bool isOnMap, string? key, JsonObject device)
    {
        if (key is not null)
        {
            device["key"] = key;
        }
        if (!isOnMap)
        {
            device["onMap"] = false;
        }
        return device;
    }

    internal static JsonNode ParseConfiguration(string json) => JsonNode.Parse(
        json, documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })!;

    private static LabFile ReadLab(FieldReader file)
    {
        var hasOldSamples = file.WholeNumber("samplesVersion", 1, SamplesVersion, fallback: 1) < SamplesVersion;
        var removed = new List<string>();
        var radios = file.Objects("radios", radio => ReadRadio(radio, hasOldSamples, removed));
        if (radios.Count(radio => radio is not { IsOnMap: false }) - removed.Count > Lab.MaxRadios)
        {
            file.Report("radios", ProblemKind.TooMany, Lab.MaxRadios);
        }
        var repeaters = file.Objects("repeaters", ReadRepeater);
        if (repeaters.Count(repeater => repeater is not { IsOnMap: false }) > Lab.MaxRepeaters)
        {
            file.Report("repeaters", ProblemKind.TooMany, Lab.MaxRepeaters);
        }
        // Older versions had a TETRA base station.
        removed.AddRange(file.Objects("baseStations", NameOfRemoved));
        if (radios.Count + repeaters.Count > Lab.MaxDevices)
        {
            file.Report("radios", ProblemKind.TooMany, Lab.MaxDevices);
        }
        ReportSameKeys(file, "radios", [.. radios.Select(radio => radio?.Key)], []);
        ReportSameKeys(file, "repeaters", [.. repeaters.Select(repeater => repeater?.Key)], [.. radios.Select(radio => radio?.Key)]);
        // The keys of the checks aren't compared with the devices, because the student can remove a device.
        var exercise = file.Has("exercise") ? file.Object("exercise", Exercise.Read) : null;
        // After a problem the whole lab is dropped, so the missing radios don't matter.
        return new([.. radios.OfType<SavedRadio>()], [.. repeaters.OfType<SavedRepeater>()]) { RemovedDevices = removed, Exercise = exercise };
    }

    private static void ReportSameKeys(FieldReader file, string list, IReadOnlyList<string?> keys, IEnumerable<string?> others)
    {
        var used = others.ToHashSet();
        foreach (var (index, key) in keys.Index().Where(item => item.Item is not null))
        {
            if (!used.Add(key))
            {
                file.Report($"{list}[{index}].key", ProblemKind.Duplicate, key!);
            }
        }
    }

    private static Position ReadPosition(FieldReader station) => new(
        (double)station.Number("x", (decimal)Lab.MapStart.X, (decimal)Lab.MapEnd.X, step: null),
        (double)station.Number("y", (decimal)Lab.MapStart.Y, (decimal)Lab.MapEnd.Y, step: null));

    private static T? ReadModel<T>(FieldReader station, IReadOnlyList<T> models, Func<T, string> nameOf) where T : class
    {
        var name = RadioModels.CurrentName(station.Text("model", int.MaxValue));
        var model = models.FirstOrDefault(model => nameOf(model) == name);
        if (model is null && name.Length > 0)
        {
            station.Report("model", ProblemKind.NotAllowed, string.Join(", ", models.Select(nameOf)));
        }
        return model;
    }

    private static void ReportInside(FieldReader station, IEnumerable<ConfigurationProblem> problems)
    {
        foreach (var problem in problems)
        {
            station.Report($"configuration.{problem.Path}", problem.Kind, problem.Details);
        }
    }

    private static string NameOfRemoved(FieldReader device)
    {
        device.IgnoreOtherFields();
        return device.Text("name", MaxNameLength);
    }

    private static SavedRepeater? ReadRepeater(FieldReader repeater)
    {
        var name = repeater.Text("name", MaxNameLength);
        var model = ReadModel(repeater, RepeaterModel.All, model => model.Name);
        var position = ReadPosition(repeater);
        var isOn = repeater.YesOrNo("isOn", true);
        var isOnMap = repeater.YesOrNo("onMap", true);
        var key = repeater.OptionalText("key", MaxNameLength);
        if (repeater.NestedJson("configuration") is not { } json || model is null)
        {
            return null;
        }
        var (codeplug, problems) = RepeaterCodeplug.Read(json, model);
        ReportInside(repeater, problems);
        return codeplug is null ? null : new(name, model, position, isOn, codeplug, isOnMap, key);
    }

    /// <summary>Gives the channels of the old samples their own frequencies. Channels with other names or frequencies stay as they are.</summary>
    private static string SeparateChannels(string json)
    {
        var configuration = ParseConfiguration(json);
        if (configuration is not JsonObject { } root || root["zones"] is not JsonArray zones)
        {
            return json;
        }
        var channels = zones.OfType<JsonObject>()
            .Where(zone => IsText(zone["name"], "Direct"))
            .SelectMany(zone => zone["channels"] as JsonArray ?? [])
            .OfType<JsonObject>();
        foreach (var channel in channels)
        {
            if (channel["name"] is JsonValue name && name.TryGetValue(out string? text) && OwnFrequencies.TryGetValue(text, out var frequency)
                && IsShared(channel["rxFrequencyMhz"]) && IsShared(channel["txFrequencyMhz"]))
            {
                channel["rxFrequencyMhz"] = frequency;
                channel["txFrequencyMhz"] = frequency;
            }
        }
        return configuration.ToJsonString(new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

        static bool IsText(JsonNode? node, string expected) =>
            node is JsonValue value && value.TryGetValue(out string? text) && text == expected;

        static bool IsShared(JsonNode? node) =>
            node is JsonValue value && value.TryGetValue(out decimal number) && number == SharedFrequency;
    }

    private static SavedRadio? ReadRadio(FieldReader radio, bool hasOldSamples, List<string> removed)
    {
        if (radio.Has("model") && RadioModels.IsRemoved(radio.Text("model", int.MaxValue)))
        {
            removed.Add(NameOfRemoved(radio));
            return null;
        }
        // The user could give a radio a name of the lab before. Now its alias is its name.
        _ = radio.Has("name");
        var model = ReadModel(radio, RadioModels.All, model => model.Name);
        var position = ReadPosition(radio);
        var volume = radio.WholeNumber("volume", 0, Radio.MaxVolume);
        var isOn = model?.PowerKey is null ? volume > 0 : radio.YesOrNo("isOn", true);
        var isOnMap = radio.YesOrNo("onMap", true);
        var key = radio.OptionalText("key", MaxNameLength);
        var zone = radio.WholeNumber("zone", 1, int.MaxValue, fallback: 1);
        var channel = radio.WholeNumber("channel", 1, int.MaxValue, fallback: 1);
        var json = radio.NestedJson("configuration");
        if (model is null || json is null)
        {
            return null;
        }

        var (codeplug, problems) = Codeplug.Read(hasOldSamples ? SeparateChannels(json) : json, model);
        ReportInside(radio, problems);
        if (codeplug is null)
        {
            return null;
        }

        var zones = codeplug.Configuration.Zones;
        if (zone > zones.Count)
        {
            radio.Report("zone", ProblemKind.OutOfRange, 1, zones.Count);
            return null;
        }
        var knobPositions = Radio.KnobPositionsOf(model, zones[zone - 1]);
        if (channel > knobPositions)
        {
            radio.Report("channel", ProblemKind.OutOfRange, 1, knobPositions);
            return null;
        }
        return new(model, position, isOn, volume, zone - 1, channel, codeplug, isOnMap, key);
    }
}

/// <param name="Volume">0 when a radio without a power key is off.</param>
public sealed record SavedRadio(
    RadioModel Model, Position Position, bool IsOn, int Volume, int ZoneIndex, int ChannelPosition, Codeplug Codeplug,
    bool IsOnMap, string? Key = null)
{
    internal static SavedRadio Of(LabRadio radio) => radio.Stored ?? new(
        radio.Radio.Model,
        radio.Position,
        radio.Radio.State != RadioState.Off,
        radio.Radio.Volume,
        radio.Radio.Configuration.Zones.ToList().IndexOf(radio.Radio.Zone),
        radio.Radio.ChannelPosition,
        radio.Codeplug,
        IsOnMap: true,
        radio.Key);
}

public sealed record SavedRepeater(string Name, RepeaterModel Model, Position Position, bool IsOn, RepeaterCodeplug Codeplug, bool IsOnMap, string? Key = null);

/// <param name="Model">Null for a repeater.</param>
/// <param name="Json">The settings.</param>
public sealed record LabFileDevice(string Key, string Name, string ModelName, RadioModel? Model, SettingsForm Form, string Json)
{
    public IReadOnlyList<FrequencyBand> Bands => Model?.Bands ?? Repeater.Bands;

    private RepeaterModel Repeater => RepeaterModel.All.Single(model => model.Name == ModelName);

    /// <summary>What is wrong with other settings for this device.</summary>
    internal IReadOnlyList<ConfigurationProblem> Check(string json) =>
        Model is { } model ? Codeplug.Read(json, model).Problems : RepeaterCodeplug.Read(json, Repeater).Problems;
}
