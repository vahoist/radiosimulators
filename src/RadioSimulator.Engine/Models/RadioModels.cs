namespace RadioSimulator.Engine.Models;

/// <summary>The models that come with the simulator. Each one is a file in the Files folder.</summary>
public static class RadioModels
{
    private const string Folder = "Models/";

    public static IReadOnlyList<string> FileNames { get; } = typeof(RadioModels).Assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith(Folder, StringComparison.Ordinal))
        .Select(name => name[Folder.Length..])
        .Order(StringComparer.Ordinal)
        .ToList();

    public static IReadOnlyList<RadioModel> All { get; } = FileNames.Select(Load).OrderBy(model => model.Maker).ToList();

    /// <summary>The names that models had in older versions. Saved labs and settings still have them.</summary>
    private static readonly IReadOnlyDictionary<string, string> FormerNames = new Dictionary<string, string>
    {
        ["R7 with keypad"] = "R7",
        ["R7 without keypad"] = "R7a",
    };

    /// <summary>Models that older versions had. A saved lab opens without them.</summary>
    private static readonly IReadOnlySet<string> RemovedNames = new HashSet<string> { "PD505", "PT580H Plus" };

    /// <summary>The name that a model has now.</summary>
    public static string CurrentName(string name) => FormerNames.GetValueOrDefault(name, name);

    /// <summary>Whether an older version had a model that this one no longer has.</summary>
    public static bool IsRemoved(string name) => RemovedNames.Contains(name);

    public static string Read(string fileName)
    {
        using var stream = typeof(RadioModels).Assembly.GetManifestResourceStream(Folder + fileName)
            ?? throw new ArgumentException($"There is no model file named {fileName}.", nameof(fileName));
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static RadioModel Load(string fileName)
    {
        var (model, problems) = RadioModelReader.Read(Read(fileName));
        return model ?? throw new InvalidDataException(
            $"{fileName}: {string.Join("; ", problems.Select(problem => $"{problem.Path} {problem.Kind}"))}");
    }
}
