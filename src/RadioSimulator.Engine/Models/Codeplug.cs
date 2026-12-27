using System.Text.Json;
using System.Text.Json.Nodes;
using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Models;

/// <summary>A configuration that suits a radio model, together with its text. Radio users call this a codeplug.</summary>
/// <param name="Json">The text that the configuration was read from.</param>
public sealed record Codeplug(string Json, RadioConfiguration Configuration)
{
    /// <returns>The codeplug, or null when the text has problems or doesn't suit the model.</returns>
    public static (Codeplug? Codeplug, IReadOnlyList<ConfigurationProblem> Problems) Read(string json, RadioModel model)
    {
        var (configuration, problems) = ConfigurationReader.Read(json);
        if (configuration is not null)
        {
            problems = ModelChecker.Check(configuration, model);
        }
        return configuration is not null && problems.Count == 0 ? (new(json, configuration), problems) : (null, problems);
    }

    /// <summary>The names of the samples that suit the model.</summary>
    public static IReadOnlyList<string> SamplesFor(RadioModel model) =>
        [.. SampleConfigurations.Names.Where(name => Read(SampleConfigurations.Read(name), model).Codeplug is not null)];

    /// <summary>The first sample that suits the model, for a radio with the given ID.</summary>
    public static Codeplug ForNewRadio(RadioModel model, int radioId)
    {
        var json = JsonNode.Parse(SampleConfigurations.Read(SamplesFor(model)[0]), documentOptions: new()
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
        })!;
        json["general"]!["radioId"] = radioId;
        json["general"]!["radioAlias"] = $"Student {radioId}";
        return Read(json.ToJsonString(new() { WriteIndented = true }), model).Codeplug!;
    }
}
