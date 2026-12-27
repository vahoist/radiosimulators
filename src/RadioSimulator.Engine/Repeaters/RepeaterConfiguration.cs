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
    PowerLevel Power);

/// <summary>The settings of a repeater, together with the text that they were read from.</summary>
public sealed record RepeaterCodeplug(string Json, RepeaterConfiguration Configuration)
{
    private const int FormatVersion = 1;
    private const int MaxNameLength = 16;

    /// <summary>For the "Repeater" zone of the sample radios. The values are the simulator's own.</summary>
    public static RepeaterCodeplug Sample { get; } = Read(RepeaterModel.ReadFile("sample.json"), RepeaterModel.Slr5500).Codeplug!;

    /// <returns>The codeplug, or null when the text has problems or doesn't suit the model.</returns>
    public static (RepeaterCodeplug? Codeplug, IReadOnlyList<ConfigurationProblem> Problems) Read(string json, RepeaterModel model)
    {
        var (configuration, problems) = JsonFile.Read(json, FormatVersion, ReadConfiguration, Check);
        return (configuration is null ? null : new(json, configuration), problems);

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
        return file.Object("channel", channel => new RepeaterConfiguration(
            alias, inactivityTimer, group, @private, emergency,
            channel.Text("name", MaxNameLength),
            ConfigurationReader.ReadFrequency(channel, "rxFrequencyMhz"),
            ConfigurationReader.ReadFrequency(channel, "txFrequencyMhz"),
            channel.WholeNumber("colorCode", 0, 15),
            channel.Choice<PowerLevel>("power", PowerLevel.High)));
    }

    private static TimeSpan Milliseconds(FieldReader general, string field, int min = 0) =>
        TimeSpan.FromMilliseconds((double)general.Number(field, min, 7000, 500));
}
