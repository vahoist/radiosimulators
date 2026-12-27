using System.Text.Json;
using System.Text.Json.Nodes;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Labs;

/// <summary>A saved lab. The format is in docs/lab-format.md.</summary>
public sealed record LabFile(IReadOnlyList<SavedRadio> Radios)
{
    public const string Extension = ".trbosim";
    public const int MaxNameLength = 24;
    private const int FormatVersion = 1;

    public static LabFile Of(Lab lab) => new([.. lab.Radios.Select(radio => new SavedRadio(
        radio.Name,
        radio.Radio.Model,
        radio.Position,
        radio.Radio.Volume,
        radio.Radio.Configuration.Zones.ToList().IndexOf(radio.Radio.Zone),
        radio.Radio.ChannelPosition,
        radio.Codeplug))]);

    /// <returns>The lab, or null when the text has problems.</returns>
    public static (LabFile? File, IReadOnlyList<ConfigurationProblem> Problems) Read(string json) =>
        JsonFile.Read(json, FormatVersion, ReadLab, (_, _) => { });

    public string ToJson() => new JsonObject
    {
        ["formatVersion"] = FormatVersion,
        ["radios"] = new JsonArray([.. Radios.Select(radio => new JsonObject
        {
            ["name"] = radio.Name,
            ["model"] = radio.Model.Name,
            ["x"] = radio.Position.X,
            ["y"] = radio.Position.Y,
            ["volume"] = radio.Volume,
            ["zone"] = radio.ZoneIndex + 1,
            ["channel"] = radio.ChannelPosition,
            ["configuration"] = ParseConfiguration(radio.Codeplug.Json),
        })]),
    }.ToJsonString(new() { WriteIndented = true });

    private static JsonNode ParseConfiguration(string json) => JsonNode.Parse(
        json, documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })!;

    private static LabFile ReadLab(FieldReader file)
    {
        var radios = file.Objects("radios", ReadRadio);
        if (radios.Count > Lab.MaxRadios)
        {
            file.Report("radios", ProblemKind.TooMany, Lab.MaxRadios);
        }
        // After a problem the whole lab is dropped, so the missing radios don't matter.
        return new([.. radios.OfType<SavedRadio>()]);
    }

    private static SavedRadio? ReadRadio(FieldReader radio)
    {
        var name = radio.Text("name", MaxNameLength);
        var modelName = radio.Text("model", int.MaxValue);
        var position = new Position(
            (double)radio.Number("x", 0, (decimal)Lab.MapSize.X, step: null),
            (double)radio.Number("y", 0, (decimal)Lab.MapSize.Y, step: null));
        var volume = radio.WholeNumber("volume", 0, Radio.MaxVolume);
        var zone = radio.WholeNumber("zone", 1, int.MaxValue, fallback: 1);
        var channel = radio.WholeNumber("channel", 1, int.MaxValue, fallback: 1);
        var json = radio.NestedJson("configuration");

        var model = RadioModels.All.FirstOrDefault(model => model.Name == modelName);
        if (model is null)
        {
            radio.Report("model", ProblemKind.NotAllowed, string.Join(", ", RadioModels.All.Select(item => item.Name)));
        }
        if (model is null || json is null)
        {
            return null;
        }

        var (codeplug, problems) = Codeplug.Read(json, model);
        foreach (var problem in problems)
        {
            radio.Report($"configuration.{problem.Path}", problem.Kind, problem.Details);
        }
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
        return new(name, model, position, volume, zone - 1, channel, codeplug);
    }
}

/// <param name="Volume">0 when the radio is off.</param>
public sealed record SavedRadio(
    string Name, RadioModel Model, Position Position, int Volume, int ZoneIndex, int ChannelPosition, Codeplug Codeplug);
