using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Repeaters;

/// <summary>What the manuals say about a repeater model.</summary>
public sealed record RepeaterModel(string Name, IReadOnlyList<Manual> Manuals, IReadOnlyList<FrequencyBand> Bands)
{
    private const int FormatVersion = 1;

    public static RepeaterModel Slr5500 { get; } = Load("slr5500.json");

    public static IReadOnlyList<RepeaterModel> All { get; } = [Slr5500];

    internal static string ReadFile(string name)
    {
        using var stream = typeof(RepeaterModel).Assembly.GetManifestResourceStream($"Repeaters/{name}")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static RepeaterModel Load(string file) =>
        JsonFile.Read(
            ReadFile(file),
            FormatVersion,
            reader => new RepeaterModel(reader.Text("name", int.MaxValue), RadioModelReader.ReadManuals(reader), RadioModelReader.ReadBands(reader)),
            (_, _) => { }).Value
        ?? throw new InvalidDataException($"{file} has problems.");
}
