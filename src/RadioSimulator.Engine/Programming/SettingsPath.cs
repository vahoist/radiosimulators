using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace RadioSimulator.Engine.Programming;

/// <summary>Paths like <c>zones[0].channels[2].colorCode</c>, which the problems of a file also use.</summary>
public static partial class SettingsPath
{
    /// <summary>The path with <c>[]</c> in place of every number.</summary>
    public static string PatternOf(string path) => Index().Replace(path, "[]");

    public static string Join(string path, string field) => path.Length == 0 ? field : $"{path}.{field}";

    /// <summary>The number of the last item in a path, starting at 0.</summary>
    public static int LastIndex(string itemPath) => int.Parse(Index().Matches(itemPath)[^1].Groups[1].ValueSpan);

    /// <summary>The list that an item belongs to.</summary>
    public static string ListOf(string itemPath) => itemPath[..itemPath.LastIndexOf('[')];

    /// <returns>The value, or null when there is none.</returns>
    internal static JsonNode? Find(JsonNode? node, string path)
    {
        foreach (var step in Step().Matches(path).Select(match => match.Value))
        {
            node = step[0] == '['
                ? node is JsonArray array && int.Parse(step.AsSpan(1..^1)) is var index && index < array.Count ? array[index] : null
                : node is JsonObject item ? item[step] : null;
        }
        return node;
    }

    /// <summary>Like <see cref="Find"/>, but <c>[]</c> stands for every item of a list.</summary>
    internal static IEnumerable<JsonNode?> FindAll(JsonNode? node, string path)
    {
        var end = path.IndexOf("[]", StringComparison.Ordinal);
        if (end < 0)
        {
            return [Find(node, path)];
        }
        return Find(node, path[..end]) is JsonArray list ? list.SelectMany(item => FindAll(item, path[(end + 2)..])) : [];
    }

    [GeneratedRegex(@"\[(\d+)\]")]
    private static partial Regex Index();

    [GeneratedRegex(@"\[\d+\]|[^.\[\]]+")]
    private static partial Regex Step();
}
