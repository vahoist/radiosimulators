namespace RadioSimulator.Engine.Configuration;

/// <summary>
/// Ready-made configurations. Radios with them can call each other. The first two are for radios without a display,
/// the third one is for radios with a display and a keypad, the fourth one for a mobile radio, and the others are for the Hytera radio in their name.
/// </summary>
public static class SampleConfigurations
{
    /// <summary>The file names of the samples.</summary>
    public static IReadOnlyList<string> Names { get; } = ["student-1.json", "student-2.json", "student-3.json", "student-4-mobile.json", "hytera-hp785.json", "hytera-hm785.json", "hytera-pd505.json", "hytera-pt580h-plus.json"];

    public static string Read(string name)
    {
        using var stream = typeof(SampleConfigurations).Assembly.GetManifestResourceStream($"Samples/{name}")
            ?? throw new ArgumentException($"There is no sample named {name}.", nameof(name));
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
