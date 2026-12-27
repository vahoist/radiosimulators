using System.Text.Json.Nodes;

namespace RadioSimulator.Engine.Tests;

internal static class JsonEditor
{
    /// <summary>Changes one field of a JSON text.</summary>
    /// <param name="path">For example <c>zones[0].channels[2].colorCode</c>.</param>
    /// <param name="value">The new value, or null to remove the field.</param>
    public static string Change(string json, string path, string? value)
    {
        var root = JsonNode.Parse(json)!;
        var steps = path.Replace("[", ".[").Split('.');
        var node = root;
        foreach (var step in steps[..^1])
        {
            node = step.StartsWith('[') ? node![int.Parse(step[1..^1])] : node![step] ??= new JsonObject();
        }

        var last = steps[^1];
        if (last.StartsWith('['))
        {
            node![int.Parse(last[1..^1])] = JsonNode.Parse(value!);
        }
        else if (value is null)
        {
            node!.AsObject().Remove(last);
        }
        else
        {
            node![last] = JsonNode.Parse(value);
        }
        return root.ToJsonString();
    }
}
