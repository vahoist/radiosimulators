using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Models;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Radios;

/// <summary>Says the technical data of a radio model in words.</summary>
public static class ParameterTexts
{
    /// <summary>Everything that the model file says about the hardware.</summary>
    public static IReadOnlyList<(string Name, string Value, Source Source)> ParametersOf(
        this IStringLocalizer<InterfaceTexts> texts, RadioModel model) =>
    [
        .. model.Bands.Select(band => (
            texts["FrequencyAndPower"].Value,
            texts["FrequencyAndPowerValue", band.MinMhz, band.MaxMhz, PowerOf(band)].Value,
            band.Source)),
        (texts["ChannelSpacing"],
            texts["ChannelSpacingValue", string.Join("; ", model.Bands.SelectMany(band => band.ChannelSpacingsKhz).Distinct().Order())],
            model.Bands[0].Source),
        (texts["NumberOfChannels"],
            model.Limits.Channels.Count.ToString(), model.Limits.Channels.Source),
        (texts["NumberOfZones"],
            model.Limits.Zones.Count.ToString(), model.Limits.Zones.Source),
        .. model.Display is { } display
            ? [(texts["DisplaySize"].Value, texts.SizeOf(display), display.Source)]
            : Array.Empty<(string, string, Source)>(),
        .. model.Parameters.Select(item => (texts.Name(item.Parameter), texts.ValueOf(item), item.Source)),
    ];

    private static string SizeOf(this IStringLocalizer<InterfaceTexts> texts, Display display) => display.Pixels is { } pixels
        ? texts["DisplaySizeValue", pixels.Width, pixels.Height]
        : texts["DisplayDiagonalValue", display.DiagonalInches!];

    private static string PowerOf(FrequencyBand band) => band.LowPowerWatts == band.HighPowerWatts
        ? $"{band.HighPowerWatts}"
        : $"{band.LowPowerWatts}–{band.HighPowerWatts}";

    public static string Name(this IStringLocalizer<InterfaceTexts> texts, Parameter parameter) => parameter switch
    {
        Parameter.Dimensions => texts["ParameterDimensions"],
        Parameter.Weight => texts["ParameterWeight"],
        Parameter.Battery => texts["ParameterBattery"],
        Parameter.BatteryLife => texts["ParameterBatteryLife"],
        Parameter.SupplyVoltage => texts["ParameterSupplyVoltage"],
        Parameter.TransmitCurrent => texts["ParameterTransmitCurrent"],
        Parameter.AnalogSensitivity => texts["ParameterAnalogSensitivity"],
        Parameter.DigitalSensitivity => texts["ParameterDigitalSensitivity"],
        Parameter.StaticSensitivity => texts["ParameterStaticSensitivity"],
        Parameter.DynamicSensitivity => texts["ParameterDynamicSensitivity"],
        Parameter.FrequencyStability => texts["ParameterFrequencyStability"],
        Parameter.AudioPower => texts["ParameterAudioPower"],
        Parameter.Bluetooth => texts["ParameterBluetooth"],
        Parameter.Wifi => texts["ParameterWifi"],
        Parameter.Gnss => texts["ParameterGnss"],
        Parameter.OperatingTemperature => texts["ParameterOperatingTemperature"],
        Parameter.Protection => texts["ParameterProtection"],
        _ => throw new UnreachableException(),
    };

    private static string ValueOf(this IStringLocalizer<InterfaceTexts> texts, TechnicalParameter item)
    {
        object[] values = [.. item.Values.Select(InCurrentCulture)];
        return item.Parameter switch
        {
            Parameter.Dimensions => texts["ParameterDimensionsValue", values],
            Parameter.Weight => texts["ParameterWeightValue", values],
            Parameter.Battery => texts["ParameterBatteryValue", values],
            Parameter.BatteryLife when values.Length == 2 => texts["ParameterBatteryLifeByMode", values],
            Parameter.BatteryLife => texts["ParameterBatteryLifeValue", values],
            Parameter.SupplyVoltage => texts["ParameterSupplyVoltageValue", values],
            Parameter.TransmitCurrent => texts["ParameterTransmitCurrentValue", values],
            Parameter.AnalogSensitivity => texts["ParameterAnalogSensitivityValue", values],
            Parameter.DigitalSensitivity => texts["ParameterDigitalSensitivityValue", values],
            Parameter.StaticSensitivity => texts["ParameterStaticSensitivityValue", values],
            Parameter.DynamicSensitivity => texts["ParameterDynamicSensitivityValue", values],
            Parameter.FrequencyStability => texts["ParameterFrequencyStabilityValue", values],
            Parameter.AudioPower => texts["ParameterAudioPowerValue", values],
            Parameter.OperatingTemperature => texts["ParameterOperatingTemperatureValue", values],
            Parameter.Bluetooth or Parameter.Wifi or Parameter.Gnss => item.Values[0] switch
            {
                "yes" => texts["ParameterYes"],
                "no" => texts["ParameterNo"],
                "some" => texts["ParameterSomeVersions"],
                var version => version,
            },
            Parameter.Protection => item.Values[0],
            _ => throw new UnreachableException(),
        };
    }

    /// <summary>The model files write numbers with a point.</summary>
    private static string InCurrentCulture(string value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            ? number.ToString(CultureInfo.CurrentCulture)
            : value;
}
