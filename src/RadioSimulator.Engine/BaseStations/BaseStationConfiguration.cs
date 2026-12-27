using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.BaseStations;

/// <summary>
/// The settings of a TETRA base station. It is a general one of our own, and not a model of any manufacturer: it has only
/// what a radio in TMO needs.
/// </summary>
/// <param name="Mcc">The code of the country. Radios with other codes don't use the station.</param>
/// <param name="Mnc">The code of the network in that country.</param>
/// <param name="CallHangTime">How long a slot is kept for the answer after a transmission.</param>
/// <param name="RxFrequencyMhz">The uplink, from the radios to the station.</param>
/// <param name="TxFrequencyMhz">The downlink, from the station to the radios.</param>
public sealed record BaseStationConfiguration(
    string Alias, int Mcc, int Mnc, TimeSpan CallHangTime, decimal RxFrequencyMhz, decimal TxFrequencyMhz);

/// <summary>The settings of a base station, together with the text that they were read from.</summary>
public sealed record BaseStationCodeplug(string Json, BaseStationConfiguration Configuration)
{
    /// <summary>What the lists of devices call it.</summary>
    public const string ModelName = "TETRA base station";

    private const int FormatVersion = 1;
    private const int MaxNameLength = 16;

    /// <summary>For the "Network" folder of the sample radio. The values are the simulator's own.</summary>
    public const string SampleJson = """
        {
          "formatVersion": 1,
          "general": { "alias": "Base station", "mcc": 1, "mnc": 1, "callHangTimeMs": 3000 },
          "carrier": { "rxFrequencyMhz": 405.025, "txFrequencyMhz": 415.025 }
        }
        """;

    public static BaseStationCodeplug Sample { get; } = Read(SampleJson).Codeplug!;

    /// <returns>The codeplug, or null when the text has problems.</returns>
    public static (BaseStationCodeplug? Codeplug, IReadOnlyList<ConfigurationProblem> Problems) Read(string json)
    {
        var (configuration, problems) = JsonFile.Read(json, FormatVersion, ReadConfiguration, (_, _) => { });
        return (configuration is null ? null : new(json, configuration), problems);
    }

    private static BaseStationConfiguration ReadConfiguration(FieldReader file)
    {
        var (alias, mcc, mnc, hangTime) = file.Object("general", general => (
            general.Text("alias", MaxNameLength),
            ConfigurationReader.ReadMcc(general),
            ConfigurationReader.ReadMnc(general),
            TimeSpan.FromMilliseconds((double)general.Number("callHangTimeMs", 0, 7000, 500))));
        return file.Object("carrier", carrier => new BaseStationConfiguration(
            alias, mcc, mnc, hangTime,
            ConfigurationReader.ReadFrequency(carrier, "rxFrequencyMhz"),
            ConfigurationReader.ReadFrequency(carrier, "txFrequencyMhz")));
    }
}
