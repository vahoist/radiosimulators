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

    public static LabFile Of(Lab lab) => new(
        [.. lab.Radios.Select(SavedRadio.Of)],
        [.. lab.Repeaters.Select(repeater => new SavedRepeater(
            repeater.Name, repeater.Repeater.Model, repeater.Position, repeater.Repeater.State != RepeaterState.Off, repeater.Codeplug))],
        [.. lab.BaseStations.Select(station => new SavedBaseStation(
            station.Name, station.Position, station.Station.State != BaseStationState.Off, station.Codeplug))]);

    /// <returns>The lab, or null when the text has problems.</returns>
    public static (LabFile? File, IReadOnlyList<ConfigurationProblem> Problems) Read(string json) =>
        JsonFile.Read(json, FormatVersion, ReadLab, (_, _) => { });

    public string ToJson() => new JsonObject
    {
        ["formatVersion"] = FormatVersion,
        ["radios"] = new JsonArray([.. Radios.Select(WriteRadio)]),
        ["repeaters"] = new JsonArray([.. Repeaters.Select(repeater => new JsonObject
        {
            ["name"] = repeater.Name,
            ["model"] = repeater.Model.Name,
            ["x"] = repeater.Position.X,
            ["y"] = repeater.Position.Y,
            ["isOn"] = repeater.IsOn,
            ["configuration"] = ParseConfiguration(repeater.Codeplug.Json),
        })]),
        ["baseStations"] = new JsonArray([.. BaseStations.Select(station => new JsonObject
        {
            ["name"] = station.Name,
            ["x"] = station.Position.X,
            ["y"] = station.Position.Y,
            ["isOn"] = station.IsOn,
            ["configuration"] = ParseConfiguration(station.Codeplug.Json),
        })]),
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
        return json;
    }

    private static JsonNode ParseConfiguration(string json) => JsonNode.Parse(
        json, documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })!;

    private static LabFile ReadLab(FieldReader file)
    {
        var radios = file.Objects("radios", ReadRadio);
        if (radios.Count > Lab.MaxRadios)
        {
            file.Report("radios", ProblemKind.TooMany, Lab.MaxRadios);
        }
        var repeaters = file.Objects("repeaters", ReadRepeater);
        if (repeaters.Count > Lab.MaxRepeaters)
        {
            file.Report("repeaters", ProblemKind.TooMany, Lab.MaxRepeaters);
        }
        var baseStations = file.Objects("baseStations", ReadBaseStation);
        if (baseStations.Count > Lab.MaxBaseStations)
        {
            file.Report("baseStations", ProblemKind.TooMany, Lab.MaxBaseStations);
        }
        // After a problem the whole lab is dropped, so the missing radios don't matter.
        return new(
            [.. radios.OfType<SavedRadio>()], [.. repeaters.OfType<SavedRepeater>()], [.. baseStations.OfType<SavedBaseStation>()]);
    }

    private static Position ReadPosition(FieldReader station) => new(
        (double)station.Number("x", 0, (decimal)Lab.MapSize.X, step: null),
        (double)station.Number("y", 0, (decimal)Lab.MapSize.Y, step: null));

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
        if (repeater.NestedJson("configuration") is not { } json || model is null)
        {
            return null;
        }
        var (codeplug, problems) = RepeaterCodeplug.Read(json, model);
        ReportInside(repeater, problems);
        return codeplug is null ? null : new(name, model, position, isOn, codeplug);
    }

    private static SavedBaseStation? ReadBaseStation(FieldReader station)
    {
        var name = station.Text("name", MaxNameLength);
        var position = ReadPosition(station);
        var isOn = station.YesOrNo("isOn", true);
        if (station.NestedJson("configuration") is not { } json)
        {
            return null;
        }
        var (codeplug, problems) = BaseStationCodeplug.Read(json);
        ReportInside(station, problems);
        return codeplug is null ? null : new(name, position, isOn, codeplug);
    }

    private static SavedRadio? ReadRadio(FieldReader radio)
    {
        var name = radio.Text("name", MaxNameLength);
        var model = ReadModel(radio, RadioModels.All, model => model.Name);
        var position = ReadPosition(radio);
        var volume = radio.WholeNumber("volume", 0, Radio.MaxVolume);
        var isOn = model?.PowerKey is null ? volume > 0 : radio.YesOrNo("isOn", true);
        var zone = radio.WholeNumber("zone", 1, int.MaxValue, fallback: 1);
        var channel = radio.WholeNumber("channel", 1, int.MaxValue, fallback: 1);
        var json = radio.NestedJson("configuration");
        if (model is null || json is null)
        {
            return null;
        }

        var (codeplug, problems) = Codeplug.Read(json, model);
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
        return new(name, model, position, isOn, volume, zone - 1, channel, codeplug);
    }
}

/// <param name="Volume">0 when a radio without a power key is off.</param>
public sealed record SavedRadio(
    string Name, RadioModel Model, Position Position, bool IsOn, int Volume, int ZoneIndex, int ChannelPosition, Codeplug Codeplug)
{
    internal static SavedRadio Of(LabRadio radio) => new(
        radio.Name,
        radio.Radio.Model,
        radio.Position,
        radio.Radio.State != RadioState.Off,
        radio.Radio.Volume,
        radio.Radio.Configuration.Zones.ToList().IndexOf(radio.Radio.Zone),
        radio.Radio.ChannelPosition,
        radio.Codeplug);
}

public sealed record SavedRepeater(string Name, RepeaterModel Model, Position Position, bool IsOn, RepeaterCodeplug Codeplug);

public sealed record SavedBaseStation(string Name, Position Position, bool IsOn, BaseStationCodeplug Codeplug);
