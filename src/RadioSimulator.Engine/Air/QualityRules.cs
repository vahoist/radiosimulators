using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Air;

public enum Link { RadioToRadio, RadioToRepeater, RepeaterToRadio }

/// <summary>Rates a call by its distance and power. The table is data, so a trainer can change it: see quality.json.</summary>
public sealed class QualityRules
{
    private const int FormatVersion = 1;
    private const decimal MaxKilometres = 1000;

    private readonly IReadOnlyDictionary<(Link, PowerLevel), Limits> _limits;

    private QualityRules(IReadOnlyDictionary<(Link, PowerLevel), Limits> limits) => _limits = limits;

    public static QualityRules Default { get; } = Load();

    /// <returns>The rules, or null when the text has problems.</returns>
    public static (QualityRules? Rules, IReadOnlyList<ConfigurationProblem> Problems) Read(string json) =>
        JsonFile.Read(json, FormatVersion, ReadRules, (_, _) => { });

    /// <returns>The quality, or null when the signal doesn't arrive.</returns>
    public Quality? Rate(Link link, PowerLevel power, double kilometres)
    {
        var limits = _limits[(link, power)];
        return kilometres <= limits.Good ? Quality.Good
            : kilometres <= limits.Moderate ? Quality.Moderate
            : kilometres <= limits.Bad ? Quality.Bad
            : null;
    }

    public Limits LimitsOf(Link link, PowerLevel power) => _limits[(link, power)];

    private static QualityRules ReadRules(FieldReader file)
    {
        var limits = new Dictionary<(Link, PowerLevel), Limits>();
        foreach (var link in Enum.GetValues<Link>())
        {
            var (low, high) = file.Object(FieldReader.NameOf(link), powers =>
                (powers.Object("low", ReadLimits), powers.Object("high", ReadLimits)));
            limits[(link, PowerLevel.Low)] = low;
            limits[(link, PowerLevel.High)] = high;
        }
        return new(limits);
    }

    private static Limits ReadLimits(FieldReader limits)
    {
        var good = limits.Number("good", 0, MaxKilometres, step: null);
        var moderate = limits.Number("moderate", good, MaxKilometres, step: null);
        var bad = limits.Number("bad", moderate, MaxKilometres, step: null);
        return new((double)good, (double)moderate, (double)bad);
    }

    private static QualityRules Load()
    {
        using var stream = typeof(QualityRules).Assembly.GetManifestResourceStream("Air/quality.json")!;
        using var reader = new StreamReader(stream);
        return Read(reader.ReadToEnd()).Rules ?? throw new InvalidDataException("quality.json has problems.");
    }

}

/// <summary>How far a call is good, moderate and bad, in kilometres.</summary>
public sealed record Limits(double Good, double Moderate, double Bad);
