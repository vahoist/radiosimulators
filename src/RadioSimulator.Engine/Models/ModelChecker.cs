using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Models;

/// <summary>Finds settings that a correct configuration has, but that a radio model can't use.</summary>
public static class ModelChecker
{
    public static IReadOnlyList<ConfigurationProblem> Check(RadioConfiguration configuration, RadioModel model)
    {
        var problems = new List<ConfigurationProblem>();
        CheckPassword(configuration.General.Password, model.PasswordEntry, problems);
        CheckButtons(configuration.Buttons, model, problems);
        CheckLimits(configuration.Zones, model.Limits, problems);
        CheckFrequencies(configuration.Zones, model.Bands, problems);
        return problems;
    }

    private static void CheckPassword(string? password, PasswordEntry? entry, List<ConfigurationProblem> problems)
    {
        if (password is null)
        {
            return;
        }
        if (entry is null)
        {
            problems.Add(new("general.password", ProblemKind.NotOnThisModel));
        }
        else if (entry.Method == PasswordMethod.KnobAndSideButtons
            && password.Skip(1).Any(digit => digit is < '1' or > '3'))
        {
            problems.Add(new("general.password", ProblemKind.SideButtonDigitsExpected));
        }
    }

    private static void CheckButtons(ButtonSettings buttons, RadioModel model, List<ConfigurationProblem> problems)
    {
        var supported = model.Functions.Select(item => item.Function).ToHashSet();
        foreach (var (button, functions) in buttons.Functions)
        {
            var hasButton = model.Has(Enum.Parse<ControlKind>(button.ToString()));
            // A long press of the power key switches the radio off, so it can't do anything else.
            var isPowerKey = model.PowerKey?.Control.ToString() == button.ToString();
            CheckPress("shortPress", functions.ShortPress, hasButton);
            CheckPress("longPress", functions.LongPress, hasButton && !isPowerKey);

            void CheckPress(string press, ButtonFunction function, bool isPossible)
            {
                if (function != ButtonFunction.Unassigned && !(isPossible && supported.Contains(function)))
                {
                    problems.Add(new($"buttons.{FieldReader.NameOf(button)}.{press}", ProblemKind.NotOnThisModel));
                }
            }
        }
    }

    private static void CheckLimits(IReadOnlyList<Zone> zones, ChannelLimits limits, List<ConfigurationProblem> problems)
    {
        if (zones.Count > limits.Zones.Count)
        {
            problems.Add(new("zones", ProblemKind.TooMany, limits.Zones.Count));
        }
        if (zones.Sum(zone => zone.Channels.Count) > limits.Channels.Count)
        {
            problems.Add(new("zones[].channels", ProblemKind.TooMany, limits.Channels.Count));
        }
        problems.AddRange(zones
            .Select((zone, index) => (zone, index))
            .Where(item => item.zone.Channels.Count > limits.ChannelsPerZone.Count)
            .Select(item => new ConfigurationProblem(
                $"zones[{item.index}].channels", ProblemKind.TooMany, limits.ChannelsPerZone.Count)));
    }

    private static void CheckFrequencies(
        IReadOnlyList<Zone> zones, IReadOnlyList<FrequencyBand> bands, List<ConfigurationProblem> problems)
    {
        var channels = zones.SelectMany(zone => zone.Channels).ToList();
        if (channels.Count == 0)
        {
            return;
        }
        var spacings = BandsOf(bands, [.. channels.SelectMany(channel => new[] { channel.RxFrequencyMhz, channel.TxFrequencyMhz })])
            .SelectMany(band => band.ChannelSpacingsKhz).Distinct().Order().ToList();
        var frequencies = new List<(decimal Frequency, string Path)>();
        foreach (var (zone, zoneIndex) in zones.Select((zone, index) => (zone, index)))
        {
            foreach (var (channel, index) in zone.Channels.Select((channel, index) => (channel, index)))
            {
                var path = $"zones[{zoneIndex}].channels[{index}]";
                frequencies.Add((channel.RxFrequencyMhz, $"{path}.rxFrequencyMhz"));
                frequencies.Add((channel.TxFrequencyMhz, $"{path}.txFrequencyMhz"));
                if (spacings.Count > 0 && channel.Analog is { } analog && !spacings.Contains(analog.BandwidthKhz))
                {
                    problems.Add(new($"{path}.bandwidthKhz", ProblemKind.NotAllowed, FieldReader.ListOf(spacings)));
                }
            }
        }

        CheckFrequencies(bands, frequencies, problems);
    }

    /// <summary>A radio or repeater is made for one band of its model, so all its frequencies must be in the same one.</summary>
    internal static void CheckFrequencies(
        IReadOnlyList<FrequencyBand> bands, IReadOnlyList<(decimal Frequency, string Path)> frequencies,
        List<ConfigurationProblem> problems)
    {
        var own = BandsOf(bands, [.. frequencies.Select(item => item.Frequency)]);
        problems.AddRange(frequencies
            .Where(item => !own.Any(band => band.Covers(item.Frequency)))
            .Select(item => bands.Any(band => band.Covers(item.Frequency))
                ? new ConfigurationProblem(item.Path, ProblemKind.SeveralBands, FrequencyBand.RangesOf(own))
                : OutOfBand(item.Path, bands)));
    }

    /// <summary>The limits of a file cover every model. This puts the bands of the model in their place.</summary>
    internal static IReadOnlyList<ConfigurationProblem> WithBands(IReadOnlyList<ConfigurationProblem> problems, IReadOnlyList<FrequencyBand> bands) =>
        [.. problems.Select(problem => problem.Kind == ProblemKind.OutOfRange && problem.Path.EndsWith("FrequencyMhz", StringComparison.Ordinal)
            ? OutOfBand(problem.Path, bands) : problem)];

    private static ConfigurationProblem OutOfBand(string path, IReadOnlyList<FrequencyBand> bands) =>
        new(path, ProblemKind.OutOfBand, FrequencyBand.RangesOf(bands));

    /// <summary>
    /// The band that the device is made for: the one with the most of its frequencies, or with the first one when two have
    /// equally many. Bands can overlap, and a model can have one band with two powers, so all bands with the same frequencies count.
    /// </summary>
    /// <returns>Nothing when no band has any of the frequencies.</returns>
    private static IReadOnlyList<FrequencyBand> BandsOf(IReadOnlyList<FrequencyBand> bands, IReadOnlyList<decimal> frequencies)
    {
        var best = bands.OrderByDescending(band => frequencies.Count(band.Covers)).ThenByDescending(band => band.Covers(frequencies[0])).First();
        var covered = frequencies.Where(best.Covers).ToList();
        return covered.Count == 0 ? [] : [.. bands.Where(band => covered.All(band.Covers))];
    }
}
