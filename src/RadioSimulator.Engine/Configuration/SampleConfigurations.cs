namespace RadioSimulator.Engine.Configuration;

/// <summary>Ready-made configurations. Radios with these two can call each other.</summary>
public static class SampleConfigurations
{
    /// <summary>The file names of the samples.</summary>
    public static IReadOnlyList<string> Names { get; } = ["student-1.json", "student-2.json"];

    public static string Read(string name)
    {
        using var stream = typeof(SampleConfigurations).Assembly.GetManifestResourceStream($"Samples/{name}")
            ?? throw new ArgumentException($"There is no sample named {name}.", nameof(name));
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
