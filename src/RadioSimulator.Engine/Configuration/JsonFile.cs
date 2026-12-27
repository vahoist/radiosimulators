using System.Text.Json;

namespace RadioSimulator.Engine.Configuration;

/// <summary>The steps that reading any of the simulator's files has in common.</summary>
internal static class JsonFile
{
    /// <param name="check">Finds problems between fields. It runs only when each field is correct by itself.</param>
    /// <returns>The value, or null when the file has problems.</returns>
    public static (T? Value, IReadOnlyList<ConfigurationProblem> Problems) Read<T>(
        string json, int formatVersion, Func<FieldReader, T> read, Action<T, List<ConfigurationProblem>> check)
        where T : class
    {
        var problems = new List<ConfigurationProblem>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowDuplicateProperties = false,
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
        }
        catch (JsonException exception)
        {
            return (null, [new("", ProblemKind.NotJson, (exception.LineNumber ?? 0) + 1)]);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (null, [new("", ProblemKind.ObjectExpected)]);
            }

            var file = new FieldReader(document.RootElement, "", problems);
            // The other fields can have a different meaning in another version, so they aren't checked.
            if (!HasSupportedVersion(document.RootElement, file, formatVersion))
            {
                return (null, problems);
            }

            var value = read(file);
            file.ReportUnknownFields();
            // After a wrong field, names can look missing only because their list couldn't be read.
            if (problems.Count == 0)
            {
                check(value, problems);
            }
            return (problems.Count == 0 ? value : null, problems);
        }
    }

    private static bool HasSupportedVersion(JsonElement root, FieldReader file, int formatVersion)
    {
        if (!file.Has("formatVersion"))
        {
            file.Report("formatVersion", ProblemKind.Missing);
            return false;
        }
        if (root.GetProperty("formatVersion") is not { ValueKind: JsonValueKind.Number } version
            || !version.TryGetInt32(out var number)
            || number != formatVersion)
        {
            file.Report("formatVersion", ProblemKind.UnsupportedVersion, formatVersion);
            return false;
        }
        return true;
    }
}
