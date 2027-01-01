using System.Text.Encodings.Web;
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
        return configuration is not null && problems.Count == 0 ? (new(json, configuration), problems) : (null, ModelChecker.WithBands(problems, model.Bands));
    }

    /// <summary>The names of the samples that suit the model.</summary>
    public static IReadOnlyList<string> SamplesFor(RadioModel model) =>
        [.. SampleConfigurations.Names.Where(name => Read(SampleConfigurations.Read(name), model).Codeplug is not null)];

    /// <summary>The same settings for another radio. Every radio has its own ID and alias.</summary>
    public static string WithIdentity(string json, int radioId, string radioAlias)
    {
        var document = JsonNode.Parse(json, documentOptions: new()
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
        })!;
        document["general"]!["radioId"] = radioId;
        document["general"]!["radioAlias"] = radioAlias;
        return document.ToJsonString(new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    /// <summary>The first sample that suits the model, for a radio with the given ID.</summary>
    public static Codeplug ForNewRadio(RadioModel model, int radioId) =>
        Read(WithIdentity(SampleConfigurations.Read(SamplesFor(model)[0]), radioId, AliasOf(radioId)), model).Codeplug!;

    /// <summary>The contacts of the samples have these names too.</summary>
    internal static string AliasOf(int radioId) => $"Student {radioId}";
}
