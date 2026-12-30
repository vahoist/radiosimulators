using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Air;

/// <summary>
/// How far a signal arrives. A rough estimate for training: one watt of the transmitter is one kilometre. Inside this distance
/// a call arrives, and outside it doesn't.
/// </summary>
public static class Range
{
    public const double KilometresPerWatt = 1;

    public static double KilometresOf(decimal watts) => (double)watts * KilometresPerWatt;

    /// <summary>
    /// The strength of a signal in dBm, for the radio to show. At the edge of the range it is what the R7 can just receive:
    /// 0.14 µV (data sheet) are -124 dBm at 50 ohms. Each time the distance halves, it grows by 12 dB, as a signal does
    /// over flat ground. The highest value is ours.
    /// </summary>
    public static int DbmAt(double kilometres, decimal watts) =>
        (int)Math.Round(Math.Min(StrongestDbm, WeakestDbm + 40 * Math.Log10(KilometresOf(watts) / Math.Max(kilometres, 0.001))));

    private const double WeakestDbm = -124;
    private const double StrongestDbm = -30;

    /// <summary>The power in the band that has the frequency. For a frequency outside all bands, the first band counts.</summary>
    internal static decimal WattsOf(IReadOnlyList<FrequencyBand> bands, decimal frequencyMhz, PowerLevel level)
    {
        var band = bands.FirstOrDefault(band => band.MinMhz <= frequencyMhz && frequencyMhz <= band.MaxMhz) ?? bands[0];
        return level == PowerLevel.High ? band.HighPowerWatts : band.LowPowerWatts;
    }
}
