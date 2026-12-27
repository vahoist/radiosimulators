using System.Diagnostics;
using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Radios;

/// <summary>Says in words what the light looks like, and what a light or a tone means.</summary>
public static class SignalTexts
{
    /// <param name="rule">What the light shows, or null when it is dark.</param>
    public static string Light(this IStringLocalizer<InterfaceTexts> texts, LedRule? rule) =>
        rule is null ? texts["LightOff"] : texts.Light(rule.Color, rule.Pattern);

    public static string Light(this IStringLocalizer<InterfaceTexts> texts, LedColor color, LedPattern pattern) => (color, pattern) switch
    {
        (LedColor.Green, LedPattern.Solid) => texts["LightSolidGreen"],
        (LedColor.Green, LedPattern.Blinking) => texts["LightBlinkingGreen"],
        (LedColor.Green, LedPattern.DoubleBlinking) => texts["LightDoubleBlinkingGreen"],
        (LedColor.Yellow, LedPattern.Solid) => texts["LightSolidYellow"],
        (LedColor.Yellow, LedPattern.Blinking) => texts["LightBlinkingYellow"],
        (LedColor.Yellow, LedPattern.DoubleBlinking) => texts["LightDoubleBlinkingYellow"],
        (LedColor.Red, LedPattern.Solid) => texts["LightSolidRed"],
        (LedColor.Red, LedPattern.Blinking) => texts["LightBlinkingRed"],
        (LedColor.Red, LedPattern.DoubleBlinking) => texts["LightDoubleBlinkingRed"],
        _ => throw new UnreachableException(),
    };

    public static string Meaning(this IStringLocalizer<InterfaceTexts> texts, LedState state) => state switch
    {
        LedState.PoweringUp => texts["StatePoweringUp"],
        LedState.Transmitting => texts["StateTransmitting"],
        LedState.SendingAlertOrEmergency => texts["StateSendingAlertOrEmergency"],
        LedState.BatteryHigh => texts["StateBatteryHigh"],
        LedState.BatteryFair => texts["StateBatteryFair"],
        LedState.BatteryLow => texts["StateBatteryLow"],
        LedState.ReceivingCall => texts["StateReceivingCall"],
        LedState.ChannelActivity => texts["StateChannelActivity"],
        LedState.ReceivingEncryptedCall => texts["StateReceivingEncryptedCall"],
        LedState.Monitoring => texts["StateMonitoring"],
        LedState.BluetoothDiscoverable => texts["StateBluetoothDiscoverable"],
        LedState.Scanning => texts["StateScanning"],
        LedState.CallAlertUnanswered => texts["StateCallAlertUnanswered"],
        LedState.SearchingSite => texts["StateSearchingSite"],
        LedState.GroupCallAlertUnanswered => texts["StateGroupCallAlertUnanswered"],
        LedState.Locked => texts["StateLocked"],
        LedState.SelfTestFailed => texts["StateSelfTestFailed"],
        LedState.ReceivingEmergency => texts["StateReceivingEmergency"],
        LedState.TransmittingOnLowBattery => texts["StateTransmittingOnLowBattery"],
        LedState.OutOfRange => texts["StateOutOfRange"],
        LedState.MuteMode => texts["StateMuteMode"],
        LedState.WrongPassword => texts["StateWrongPassword"],
        LedState.BatteryMismatch => texts["StateBatteryMismatch"],
        LedState.FlexibleReceiveList => texts["StateFlexibleReceiveList"],
        _ => throw new UnreachableException(),
    };

    public static string Meaning(this IStringLocalizer<InterfaceTexts> texts, RadioTone tone) => tone switch
    {
        RadioTone.PowerUp => texts["TonePowerUp"],
        RadioTone.Positive => texts["TonePositive"],
        RadioTone.Negative => texts["ToneNegative"],
        RadioTone.Alert => texts["ToneAlert"],
        RadioTone.TalkPermit => texts["ToneTalkPermit"],
        RadioTone.Key => texts["ToneKey"],
        RadioTone.TalkProhibit => texts["ToneTalkProhibit"],
        RadioTone.PasswordPrompt => texts["TonePasswordPrompt"],
        RadioTone.EmergencyAcknowledged => texts["ToneEmergencyAcknowledged"],
        RadioTone.EmergencyReceived => texts["ToneEmergencyReceived"],
        _ => throw new UnreachableException(),
    };
}
