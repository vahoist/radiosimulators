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

    /// <summary>The power in the first band that has the frequency. TETRA radios in TMO have no frequency, so their first band counts.</summary>
    internal static decimal WattsOf(IReadOnlyList<FrequencyBand> bands, decimal frequencyMhz, PowerLevel level)
    {
        var band = bands.FirstOrDefault(band => band.MinMhz <= frequencyMhz && frequencyMhz <= band.MaxMhz) ?? bands[0];
        return level == PowerLevel.High ? band.HighPowerWatts : band.LowPowerWatts;
    }
}
