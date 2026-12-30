using System.Globalization;
using System.Text.Json;

namespace RadioSimulator.Engine.Configuration;

/// <summary>
/// Reads the fields of one JSON object. A wrong field is added to the list of problems and
/// replaced with a harmless value, so that one pass finds every problem in the file.
/// </summary>
internal sealed class FieldReader(JsonElement element, string path, List<ConfigurationProblem> problems)
{
    private const string Infinite = "infinite";

    private readonly HashSet<string> _known = [];

    public string PathOf(string field) => path.Length == 0 ? field : $"{path}.{field}";

    public void Report(string field, ProblemKind kind, params object[] details) =>
        problems.Add(new ConfigurationProblem(PathOf(field), kind, details));

    public bool Has(string field) => TryGet(field, out _);

    public string Text(string field, int maxLength, string? fallback = null)
    {
        if (!TryGetRequired(field, fallback is not null, out var value))
        {
            return fallback ?? "";
        }
        if (value.ValueKind != JsonValueKind.String)
        {
            Report(field, ProblemKind.TextExpected);
            return "";
        }

        var text = value.GetString()!;
        if (string.IsNullOrWhiteSpace(text))
        {
            Report(field, ProblemKind.Missing);
        }
        else if (text.Length > maxLength)
        {
            Report(field, ProblemKind.TooLong, maxLength);
        }
        return text;
    }

    public string? OptionalText(string field, int maxLength) => Has(field) ? Text(field, maxLength) : null;

    public decimal Number(string field, decimal min, decimal max, decimal? step = 1, decimal? fallback = null)
    {
        if (!TryGetRequired(field, fallback is not null, out var value))
        {
            return fallback ?? min;
        }
        if (value.ValueKind != JsonValueKind.Number)
        {
            Report(field, ProblemKind.NumberExpected);
            return min;
        }
        if (!value.TryGetDecimal(out var number) || number < min || number > max)
        {
            Report(field, ProblemKind.OutOfRange, min, max);
            return min;
        }
        if (step is { } s && (number - min) % s != 0)
        {
            Report(field, ProblemKind.NotInSteps, min, max, s);
            return min;
        }
        return number;
    }

    public int WholeNumber(string field, int min, int max, int? fallback = null) =>
        (int)Number(field, min, max, step: 1, fallback);

    /// <summary>Tells whether the field holds the word "infinite" instead of a number.</summary>
    public bool IsInfinite(string field) =>
        TryGet(field, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() == Infinite;

    public bool YesOrNo(string field, bool fallback)
    {
        if (!TryGet(field, out var value))
        {
            return fallback;
        }
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            Report(field, ProblemKind.YesOrNoExpected);
            return fallback;
        }
        return value.GetBoolean();
    }

    public T Choice<T>(string field, T? fallback = null) where T : struct, Enum
    {
        if (!TryGetRequired(field, fallback is not null, out var value))
        {
            return fallback ?? default;
        }
        return ParseChoice<T>(value, PathOf(field)) ?? default;
    }

    public decimal NumberChoice(string field, decimal[] allowed, decimal? fallback = null)
    {
        if (!TryGetRequired(field, fallback is not null, out var value))
        {
            return fallback ?? allowed[0];
        }
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) && allowed.Contains(number))
        {
            return number;
        }
        Report(field, ProblemKind.NotAllowed, ListOf(allowed));
        return allowed[0];
    }

    public IReadOnlyList<T> Choices<T>(string field, IReadOnlyList<T> fallback) where T : struct, Enum =>
        Has(field)
            ? Items(field).Select(item => ParseChoice<T>(item.Element, item.Path)).OfType<T>().ToList()
            : fallback;

    public IReadOnlyList<decimal> Numbers(string field)
    {
        var numbers = new List<decimal>();
        foreach (var (item, itemPath) in Items(field))
        {
            if (item.ValueKind == JsonValueKind.Number && item.TryGetDecimal(out var number))
            {
                numbers.Add(number);
            }
            else
            {
                problems.Add(new ConfigurationProblem(itemPath, ProblemKind.NumberExpected));
            }
        }
        return numbers;
    }

    public IReadOnlyList<string> Texts(string field)
    {
        var texts = new List<string>();
        foreach (var (item, itemPath) in Items(field))
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                texts.Add(item.GetString()!);
            }
            else
            {
                problems.Add(new ConfigurationProblem(itemPath, ProblemKind.TextExpected));
                texts.Add("");
            }
        }
        return texts;
    }

    public IReadOnlyList<T> Objects<T>(string field, Func<FieldReader, T> read)
    {
        var results = new List<T>();
        foreach (var (item, itemPath) in Items(field))
        {
            results.Add(ReadObject(item, itemPath, read));
        }
        return results;
    }

    /// <summary>Reads a nested object. A missing one is read as an empty object, so its own required fields are reported.</summary>
    public T Object<T>(string field, Func<FieldReader, T> read) =>
        TryGet(field, out var value)
            ? ReadObject(value, PathOf(field), read)
            : read(new FieldReader(EmptyObject, PathOf(field), problems));

    /// <summary>The text of a nested object that has its own format, or null when it is missing.</summary>
    public string? NestedJson(string field) => TryGetRequired(field, optional: false, out var value) ? value.GetRawText() : null;

    /// <summary>For an object that is left out, so its content doesn't matter.</summary>
    public void IgnoreOtherFields() => _known.UnionWith(element.EnumerateObject().Select(property => property.Name));

    /// <summary>Reports fields that the format doesn't have. Call this after reading all the others.</summary>
    public void ReportUnknownFields()
    {
        foreach (var property in element.EnumerateObject().Where(property => !_known.Contains(property.Name)))
        {
            Report(property.Name, ProblemKind.UnknownField);
        }
    }

    private static readonly JsonElement EmptyObject = JsonDocument.Parse("{}").RootElement;

    private T ReadObject<T>(JsonElement value, string valuePath, Func<FieldReader, T> read)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            problems.Add(new ConfigurationProblem(valuePath, ProblemKind.ObjectExpected));
            // The one problem is enough, so the fields that are missing as a result aren't reported.
            return read(new FieldReader(EmptyObject, valuePath, []));
        }

        var reader = new FieldReader(value, valuePath, problems);
        var result = read(reader);
        reader.ReportUnknownFields();
        return result;
    }

    private IEnumerable<(JsonElement Element, string Path)> Items(string field)
    {
        if (!TryGet(field, out var value))
        {
            return [];
        }
        if (value.ValueKind != JsonValueKind.Array)
        {
            Report(field, ProblemKind.ListExpected);
            return [];
        }
        return value.EnumerateArray().Select((item, index) => (item, $"{PathOf(field)}[{index}]"));
    }

    private T? ParseChoice<T>(JsonElement value, string valuePath) where T : struct, Enum
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            foreach (var choice in Enum.GetValues<T>())
            {
                if (NameOf(choice) == value.GetString())
                {
                    return choice;
                }
            }
        }
        problems.Add(new ConfigurationProblem(
            valuePath, ProblemKind.NotAllowed, string.Join(", ", Enum.GetValues<T>().Select(NameOf))));
        return null;
    }

    /// <summary>The numbers as the file writes them.</summary>
    public static string ListOf(IEnumerable<decimal> numbers) =>
        string.Join(", ", numbers.Select(number => number.ToString(CultureInfo.InvariantCulture)));

    /// <summary>The word that the file uses for a choice.</summary>
    public static string NameOf<T>(T choice) where T : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(choice.ToString());

    private bool TryGet(string field, out JsonElement value)
    {
        _known.Add(field);
        return element.TryGetProperty(field, out value);
    }

    private bool TryGetRequired(string field, bool optional, out JsonElement value)
    {
        var found = TryGet(field, out value);
        if (!found && !optional)
        {
            Report(field, ProblemKind.Missing);
        }
        return found;
    }
}
