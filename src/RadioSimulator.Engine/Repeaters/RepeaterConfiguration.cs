using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Repeaters;

/// <summary>
/// The settings of a repeater in digital single-site mode. The numbers are sections of the CPS help, MN006055A01-AB.
/// The SLR 5500 stores 64 channels and works on one of them, so the simulator has only that one.
/// </summary>
/// <param name="InactivityTimer">2.4.1.1, SIT. How long the repeater transmits after the last radio.</param>
/// <param name="GroupCallHangTime">2.4.1.18</param>
/// <param name="PrivateCallHangTime">2.4.1.19</param>
/// <param name="EmergencyCallHangTime">2.4.1.20</param>
/// <param name="ColorCode">2.46.1.8</param>
/// <param name="Access">Who may use the repeater (2.10.5).</param>
public sealed record RepeaterConfiguration(
    string Alias,
    TimeSpan InactivityTimer,
    TimeSpan GroupCallHangTime,
    TimeSpan PrivateCallHangTime,
    TimeSpan EmergencyCallHangTime,
    string ChannelName,
    decimal RxFrequencyMhz,
    decimal TxFrequencyMhz,
    int ColorCode,
    PowerLevel Power,
    RepeaterAccess Access);

/// <summary>Restricted Access to System, RAS. It protects only the way to the repeater: calls between radios don't need it.</summary>
/// <param name="Authentication">2.10.5.1. A new repeater of ours has it disabled, and a real one enabled with the key 000000.</param>
/// <param name="RasKey">2.10.5.7. Null when the authentication is disabled.</param>
/// <param name="Ranges">2.10.5.9. Null without the check of radio IDs (2.10.5.8).</param>
public sealed record RepeaterAccess(RasAuthentication Authentication, string? RasKey, IReadOnlyList<RadioIdRange>? Ranges)
{
    /// <summary>Whether a radio may use the repeater.</summary>
    /// <param name="rasKey">The key that the radio shows, or null.</param>
    /// <returns>Null when it may.</returns>
    public AccessProblem? Check(string? rasKey, int radioId)
    {
        if (Authentication == RasAuthentication.Disabled)
        {
            return rasKey is null ? null : AccessProblem.KeyNotExpected;
        }
        if (rasKey is null)
        {
            if (Authentication == RasAuthentication.Enabled)
            {
                return AccessProblem.KeyMissing;
            }
        }
        else if (rasKey != RasKey)
        {
            return AccessProblem.WrongKey;
        }
        return Ranges is null || IsAllowed(radioId) ? null : AccessProblem.RadioIdNotAllowed;
    }

    /// <summary>The help doesn't say what happens outside all ranges, or in two of them. A blocked range wins, and an allowed one blocks the rest.</summary>
    private bool IsAllowed(int radioId)
    {
        var own = Ranges!.Where(range => range.Min <= radioId && radioId <= range.Max).ToList();
        return own.Count > 0 ? own.All(range => range.IsAllowed) : !Ranges!.Any(range => range.IsAllowed);
    }
}

public enum RasAuthentication
{
    /// <summary>Only radios without a RAS key can use the repeater.</summary>
    Disabled,

    /// <summary>Only radios with the same RAS key can.</summary>
    Enabled,

    /// <summary>Radios with the same key and radios without a key can.</summary>
    Migration,
}

public enum AccessProblem { KeyNotExpected, KeyMissing, WrongKey, RadioIdNotAllowed }

/// <param name="Name">For the list on the screen. CPS has no names for ranges.</param>
/// <param name="Min">2.10.5.11</param>
/// <param name="Max">2.10.5.12</param>
/// <param name="IsAllowed">2.10.5.13</param>
public sealed record RadioIdRange(string Name, int Min, int Max, bool IsAllowed);

/// <summary>The settings of a repeater, together with the text that they were read from.</summary>
public sealed record RepeaterCodeplug(string Json, RepeaterConfiguration Configuration)
{
    private const int FormatVersion = 1;
    private const int MaxNameLength = 16;
    private const int MaxRadioId = 16776415;

    // 2.10.5.9
    private const int MaxRanges = 64;

    /// <summary>For the "Repeater" zone of the sample radios. The values are the simulator's own.</summary>
    public static RepeaterCodeplug Sample { get; } = Read(RepeaterModel.ReadFile("sample.json"), RepeaterModel.Slr5500).Codeplug!;

    /// <returns>The codeplug, or null when the text has problems or doesn't suit the model.</returns>
    public static (RepeaterCodeplug? Codeplug, IReadOnlyList<ConfigurationProblem> Problems) Read(string json, RepeaterModel model)
    {
        var (configuration, problems) = JsonFile.Read(json, FormatVersion, ReadConfiguration, Check);
        return (configuration is null ? null : new(json, configuration), ModelChecker.WithBands(problems, model.Bands));

        void Check(RepeaterConfiguration value, List<ConfigurationProblem> found)
        {
            CheckHangTime(value.GroupCallHangTime, "groupCallHangTimeMs");
            CheckHangTime(value.PrivateCallHangTime, "privateCallHangTimeMs");
            CheckHangTime(value.EmergencyCallHangTime, "emergencyCallHangTimeMs");
            ModelChecker.CheckFrequencies(
                model.Bands,
                [(value.RxFrequencyMhz, "channel.rxFrequencyMhz"), (value.TxFrequencyMhz, "channel.txFrequencyMhz")],
                found);

            // 2.4.1.18, notice: no hang time is longer than the inactivity timer.
            void CheckHangTime(TimeSpan time, string field)
            {
                if (time > value.InactivityTimer)
                {
                    found.Add(new($"general.{field}", ProblemKind.LongerThanInactivityTimer, value.InactivityTimer.TotalMilliseconds));
                }
            }
        }
    }

    private static RepeaterConfiguration ReadConfiguration(FieldReader file)
    {
        var (alias, inactivityTimer, group, @private, emergency) = file.Object("general", general => (
            general.Text("alias", MaxNameLength),
            Milliseconds(general, "inactivityTimerMs", min: 1000),
            Milliseconds(general, "groupCallHangTimeMs"),
            Milliseconds(general, "privateCallHangTimeMs"),
            Milliseconds(general, "emergencyCallHangTimeMs")));
        var access = file.Object("security", ReadAccess);
        return file.Object("channel", channel => new RepeaterConfiguration(
            alias, inactivityTimer, group, @private, emergency,
            channel.Text("name", MaxNameLength),
            ConfigurationReader.ReadFrequency(channel, "rxFrequencyMhz"),
            ConfigurationReader.ReadFrequency(channel, "txFrequencyMhz"),
            channel.WholeNumber("colorCode", 0, 15),
            channel.Choice<PowerLevel>("power", PowerLevel.High),
            access));
    }

    private static RepeaterAccess ReadAccess(FieldReader security)
    {
        var authentication = security.Choice<RasAuthentication>("authentication", RasAuthentication.Disabled);
        string[] fields = ["rasKey", "radioIdRangeCheck", "radioIdRanges"];
        if (authentication == RasAuthentication.Disabled)
        {
            foreach (var field in fields.Where(security.Has))
            {
                security.Report(field, ProblemKind.RasOnly);
            }
            return new(authentication, null, null);
        }

        var key = ConfigurationReader.ReadRasKey(security, "rasKey");
        var hasCheck = security.YesOrNo("radioIdRangeCheck", false);
        var ranges = security.Objects("radioIdRanges", ReadRange);
        if (ranges.Count > MaxRanges)
        {
            security.Report("radioIdRanges", ProblemKind.TooMany, MaxRanges);
        }
        return new(authentication, key, hasCheck ? ranges : null);
    }

    private static RadioIdRange ReadRange(FieldReader range)
    {
        var name = range.Text("name", MaxNameLength);
        var min = range.WholeNumber("min", 1, MaxRadioId);
        var max = range.WholeNumber("max", 1, MaxRadioId);
        if (max < min)
        {
            range.Report("max", ProblemKind.OutOfRange, min, MaxRadioId);
        }
        return new(name, min, max, range.YesOrNo("allow", true));
    }

    private static TimeSpan Milliseconds(FieldReader general, string field, int min = 0) =>
        TimeSpan.FromMilliseconds((double)general.Number(field, min, 7000, 500));
}
