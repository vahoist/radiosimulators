using System.Text.Json;
using System.Text.Json.Nodes;
using RadioSimulator.Engine.BaseStations;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Labs;

/// <summary>A saved lab. The format is in docs/lab-format.md.</summary>
public sealed record LabFile(
    IReadOnlyList<SavedRadio> Radios, IReadOnlyList<SavedRepeater> Repeaters, IReadOnlyList<SavedBaseStation> BaseStations)
{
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

    public static LabFile Of(Lab lab) => new(
        [.. lab.Devices.OfType<LabRadio>().Select(SavedRadio.Of)],
        [.. lab.Devices.OfType<LabRepeater>().Select(repeater => new SavedRepeater(
            repeater.Name, repeater.Repeater.Model, repeater.Position, 
            repeater.IsOnMap ? repeater.Repeater.State != RepeaterState.Off : repeater.WasOn, repeater.Codeplug, repeater.IsOnMap))],
        [.. lab.Devices.OfType<LabBaseStation>().Select(station => new SavedBaseStation(
            station.Name, station.Position, 
            station.IsOnMap ? station.Station.State != BaseStationState.Off : station.WasOn, station.Codeplug, station.IsOnMap))]);

    /// <returns>The lab, or null when the text has problems.</returns>
    public static (LabFile? File, IReadOnlyList<ConfigurationProblem> Problems) Read(string json) =>
        JsonFile.Read(json, FormatVersion, ReadLab, (_, _) => { });

    public string ToJson() => new JsonObject
    {
        ["formatVersion"] = FormatVersion,
        ["samplesVersion"] = SamplesVersion,
        ["radios"] = new JsonArray([.. Radios.Select(WriteRadio)]),
        ["repeaters"] = new JsonArray([.. Repeaters.Select(repeater => WithPlace(repeater.IsOnMap, new()
        {
            ["name"] = repeater.Name,
            ["model"] = repeater.Model.Name,
            ["x"] = repeater.Position.X,
            ["y"] = repeater.Position.Y,
            ["isOn"] = repeater.IsOn,
            ["configuration"] = ParseConfiguration(repeater.Codeplug.Json),
        }))]),
        ["baseStations"] = new JsonArray([.. BaseStations.Select(station => WithPlace(station.IsOnMap, new()
        {
            ["name"] = station.Name,
            ["x"] = station.Position.X,
            ["y"] = station.Position.Y,
            ["isOn"] = station.IsOn,
            ["configuration"] = ParseConfiguration(station.Codeplug.Json),
        }))]),
    }.ToJsonString(new() { WriteIndented = true });

    private static JsonObject WriteRadio(SavedRadio radio)
    {
        var json = new JsonObject
        {
            ["name"] = radio.Name,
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
        return WithPlace(radio.IsOnMap, json);
    }

    private static JsonObject WithPlace(bool isOnMap, JsonObject device)
    {
        if (!isOnMap)
        {
            device["onMap"] = false;
        }
        return device;
    }

    private static JsonNode ParseConfiguration(string json) => JsonNode.Parse(
        json, documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })!;

    private static LabFile ReadLab(FieldReader file)
    {
        var hasOldSamples = file.WholeNumber("samplesVersion", 1, SamplesVersion, fallback: 1) < SamplesVersion;
        var radios = file.Objects("radios", radio => ReadRadio(radio, hasOldSamples));
        if (radios.Count(radio => radio is not { IsOnMap: false }) > Lab.MaxRadios)
        {
            file.Report("radios", ProblemKind.TooMany, Lab.MaxRadios);
        }
        var repeaters = file.Objects("repeaters", ReadRepeater);
        if (repeaters.Count(repeater => repeater is not { IsOnMap: false }) > Lab.MaxRepeaters)
        {
            file.Report("repeaters", ProblemKind.TooMany, Lab.MaxRepeaters);
        }
        var baseStations = file.Objects("baseStations", ReadBaseStation);
        if (baseStations.Count(station => station is not { IsOnMap: false }) > Lab.MaxBaseStations)
        {
            file.Report("baseStations", ProblemKind.TooMany, Lab.MaxBaseStations);
        }
        if (radios.Count + repeaters.Count + baseStations.Count > Lab.MaxDevices)
        {
            file.Report("radios", ProblemKind.TooMany, Lab.MaxDevices);
        }
        // After a problem the whole lab is dropped, so the missing radios don't matter.
        return new(
            [.. radios.OfType<SavedRadio>()], [.. repeaters.OfType<SavedRepeater>()], [.. baseStations.OfType<SavedBaseStation>()]);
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

    private static SavedRepeater? ReadRepeater(FieldReader repeater)
    {
        var name = repeater.Text("name", MaxNameLength);
        var model = ReadModel(repeater, RepeaterModel.All, model => model.Name);
        var position = ReadPosition(repeater);
        var isOn = repeater.YesOrNo("isOn", true);
        var isOnMap = repeater.YesOrNo("onMap", true);
        if (repeater.NestedJson("configuration") is not { } json || model is null)
        {
            return null;
        }
        var (codeplug, problems) = RepeaterCodeplug.Read(json, model);
        ReportInside(repeater, problems);
        return codeplug is null ? null : new(name, model, position, isOn, codeplug, isOnMap);
    }

    private static SavedBaseStation? ReadBaseStation(FieldReader station)
    {
        var name = station.Text("name", MaxNameLength);
        var position = ReadPosition(station);
        var isOn = station.YesOrNo("isOn", true);
        var isOnMap = station.YesOrNo("onMap", true);
        if (station.NestedJson("configuration") is not { } json)
        {
            return null;
        }
        var (codeplug, problems) = BaseStationCodeplug.Read(json);
        ReportInside(station, problems);
        return codeplug is null ? null : new(name, position, isOn, codeplug, isOnMap);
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

    private static SavedRadio? ReadRadio(FieldReader radio, bool hasOldSamples)
    {
        var name = radio.Text("name", MaxNameLength);
        var model = ReadModel(radio, RadioModels.All, model => model.Name);
        var position = ReadPosition(radio);
        var volume = radio.WholeNumber("volume", 0, Radio.MaxVolume);
        var isOn = model?.PowerKey is null ? volume > 0 : radio.YesOrNo("isOn", true);
        var isOnMap = radio.YesOrNo("onMap", true);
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
        return new(name, model, position, isOn, volume, zone - 1, channel, codeplug, isOnMap);
    }
}

/// <param name="Volume">0 when a radio without a power key is off.</param>
public sealed record SavedRadio(
    string Name, RadioModel Model, Position Position, bool IsOn, int Volume, int ZoneIndex, int ChannelPosition, Codeplug Codeplug,
    bool IsOnMap)
{
    internal static SavedRadio Of(LabRadio radio) => radio.Stored is { } stored ? stored with { Name = radio.Name } : new(
        radio.Name,
        radio.Radio.Model,
        radio.Position,
        radio.Radio.State != RadioState.Off,
        radio.Radio.Volume,
        radio.Radio.Configuration.Zones.ToList().IndexOf(radio.Radio.Zone),
        radio.Radio.ChannelPosition,
        radio.Codeplug,
        IsOnMap: true);
}

public sealed record SavedRepeater(string Name, RepeaterModel Model, Position Position, bool IsOn, RepeaterCodeplug Codeplug, bool IsOnMap);

public sealed record SavedBaseStation(string Name, Position Position, bool IsOn, BaseStationCodeplug Codeplug, bool IsOnMap);
