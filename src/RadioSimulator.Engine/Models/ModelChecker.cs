using System.Globalization;
using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Models;

/// <summary>Finds settings that a correct configuration has, but that a radio model can't use.</summary>
public static class ModelChecker
{
    public static IReadOnlyList<ConfigurationProblem> Check(RadioConfiguration configuration, RadioModel model)
    {
        var problems = new List<ConfigurationProblem>();
        if (!CheckTechnology(configuration, model.Technology, problems))
        {
            // The other settings of a radio of another technology don't matter.
            return problems;
        }
        CheckPassword(configuration.General.Password, model.PasswordEntry, problems);
        CheckButtons(configuration.Buttons, model, problems);
        CheckLimits(configuration.Zones, model.Limits, problems);
        CheckFrequencies(configuration.Zones, model.Bands, problems);
        return problems;
    }

    private static bool CheckTechnology(
        RadioConfiguration configuration, Technology technology, List<ConfigurationProblem> problems)
    {
        if (technology == Technology.Dmr && configuration.Tetra is not null)
        {
            problems.Add(new("tetra", ProblemKind.NotOnThisModel));
        }
        problems.AddRange(
            from zone in configuration.Zones.Select((zone, index) => (zone, index))
            from channel in zone.zone.Channels.Select((channel, index) => (channel, index))
            where channel.channel.Tetra is null == (technology == Technology.Tetra)
            select new ConfigurationProblem($"zones[{zone.index}].channels[{channel.index}].type", ProblemKind.NotOnThisModel));
        return problems.Count == 0;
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
        var supported = model.Functions.Select(item => item.Function).Append(ButtonFunction.Unassigned).ToHashSet();
        foreach (var (button, functions) in buttons.Functions)
        {
            var path = $"buttons.{FieldReader.NameOf(button)}";
            if (functions == new ButtonFunctions(ButtonFunction.Unassigned, ButtonFunction.Unassigned))
            {
                continue;
            }
            if (!model.Has(Enum.Parse<ControlKind>(button.ToString())))
            {
                problems.Add(new(path, ProblemKind.NotOnThisModel));
                continue;
            }
            if (!supported.Contains(functions.ShortPress))
            {
                problems.Add(new($"{path}.shortPress", ProblemKind.NotOnThisModel));
            }
            // A long press of the power key switches the radio off, so it can't do anything else.
            var isPowerKey = model.PowerKey?.Control.ToString() == button.ToString();
            if (!supported.Contains(functions.LongPress) || (isPowerKey && functions.LongPress != ButtonFunction.Unassigned))
            {
                problems.Add(new($"{path}.longPress", ProblemKind.NotOnThisModel));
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
        var frequencies = new List<(decimal Frequency, string Path)>();
        var withFrequency = zones.SelectMany(zone => zone.Channels).FirstOrDefault(HasFrequency);
        if (withFrequency is null)
        {
            return;
        }
        var band = BandOf(bands, withFrequency.RxFrequencyMhz);
        foreach (var (zone, zoneIndex) in zones.Select((zone, index) => (zone, index)))
        {
            foreach (var (channel, index) in zone.Channels.Select((channel, index) => (channel, index)))
            {
                var path = $"zones[{zoneIndex}].channels[{index}]";
                if (channel.Tetra is not null)
                {
                    if (HasFrequency(channel))
                    {
                        frequencies.Add((channel.RxFrequencyMhz, $"{path}.frequencyMhz"));
                    }
                    continue;
                }
                frequencies.Add((channel.RxFrequencyMhz, $"{path}.rxFrequencyMhz"));
                frequencies.Add((channel.TxFrequencyMhz, $"{path}.txFrequencyMhz"));
                if (band is not null && channel.Analog is { } analog && !band.ChannelSpacingsKhz.Contains(analog.BandwidthKhz))
                {
                    problems.Add(new($"{path}.bandwidthKhz", ProblemKind.NotAllowed, FieldReader.ListOf(band.ChannelSpacingsKhz)));
                }
            }
        }

        CheckFrequencies(bands, frequencies, problems);
    }

    /// <summary>A talk group of a TETRA network gets its frequency from the base station.</summary>
    private static bool HasFrequency(Channel channel) => channel.Tetra is not { Mode: TetraMode.Tmo };

    /// <summary>The first frequency decides which band this radio or repeater is made for. The others must be in the same one.</summary>
    internal static void CheckFrequencies(
        IReadOnlyList<FrequencyBand> bands, IReadOnlyList<(decimal Frequency, string Path)> frequencies,
        List<ConfigurationProblem> problems)
    {
        var allowed = BandOf(bands, frequencies[0].Frequency) is { } band ? [band] : bands;
        var ranges = string.Join(", ", allowed.Select(band => string.Create(
            CultureInfo.InvariantCulture, $"{band.MinMhz}–{band.MaxMhz}")));
        problems.AddRange(frequencies
            .Where(item => !allowed.Any(band => Covers(band, item.Frequency)))
            .Select(item => new ConfigurationProblem(item.Path, ProblemKind.OutOfBand, ranges)));
    }

    private static FrequencyBand? BandOf(IReadOnlyList<FrequencyBand> bands, decimal frequency) =>
        bands.FirstOrDefault(band => Covers(band, frequency));

    private static bool Covers(FrequencyBand band, decimal frequency) =>
        frequency >= band.MinMhz && frequency <= band.MaxMhz;
}
