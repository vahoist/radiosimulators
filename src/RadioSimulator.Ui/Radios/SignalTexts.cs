using System.Diagnostics;
using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Radios;

/// <summary>Says in words what the radio does, what the light looks like, and what a light or a tone means.</summary>
public static class SignalTexts
{
    public static string Status(this IStringLocalizer<InterfaceTexts> texts, RadioState state) => state switch
    {
        RadioState.Off => texts["RadioIsOff"],
        RadioState.StartingUp => texts["StatePoweringUp"],
        RadioState.EnteringPassword => texts["RadioWaitsForPassword"],
        RadioState.Locked => texts["StateLocked"],
        RadioState.EnteringPuk => texts["RadioWaitsForPuk"],
        RadioState.ChoosingPassword => texts["RadioWaitsForNewPin"],
        RadioState.Idle => texts["RadioIsReady"],
        RadioState.WakingRepeater => texts["RadioWakesRepeater"],
        RadioState.Transmitting => texts["StateTransmitting"],
        RadioState.Receiving => texts["StateReceivingCall"],
        RadioState.Menu => texts["RadioShowsMenu"],
        RadioState.SendingEmergency => texts["RadioSendsEmergency"],
        _ => throw new UnreachableException(),
    };

    /// <param name="rule">What the light shows, or null when it is dark.</param>
    public static string Light(this IStringLocalizer<InterfaceTexts> texts, LedRule? rule) =>
        rule is null ? texts["LightDark"] : texts.Light(rule.Color, rule.Pattern);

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
        (LedColor.Green, LedPattern.SlowBlinking) => texts["LightSlowBlinkingGreen"],
        (LedColor.Green, LedPattern.FastBlinking) => texts["LightFastBlinkingGreen"],
        (LedColor.Yellow, LedPattern.SlowBlinking) => texts["LightSlowBlinkingYellow"],
        (LedColor.Yellow, LedPattern.FastBlinking) => texts["LightFastBlinkingYellow"],
        (LedColor.Red, LedPattern.SlowBlinking) => texts["LightSlowBlinkingRed"],
        (LedColor.Red, LedPattern.FastBlinking) => texts["LightFastBlinkingRed"],
        (LedColor.Orange, LedPattern.Solid) => texts["LightSolidOrange"],
        (LedColor.Orange, LedPattern.Blinking) => texts["LightBlinkingOrange"],
        (LedColor.Orange, LedPattern.SlowBlinking) => texts["LightSlowBlinkingOrange"],
        (LedColor.Orange, LedPattern.FastBlinking) => texts["LightFastBlinkingOrange"],
        (LedColor.Orange, LedPattern.DoubleBlinking) => texts["LightDoubleBlinkingOrange"],
        _ => throw new UnreachableException(),
    };

    public static string Light(this IStringLocalizer<InterfaceTexts> texts, ChargerRule rule) => (rule.Color, rule.OtherColor) switch
    {
        (_, null) => texts.Light(rule.Color, rule.Pattern),
        (LedColor.Red, LedColor.Green) => texts["LightRedAndGreen"],
        (LedColor.Orange, LedColor.Green) => texts["LightOrangeAndGreen"],
        _ => throw new UnreachableException(),
    };

    public static string Meaning(this IStringLocalizer<InterfaceTexts> texts, ChargerState state) => state switch
    {
        ChargerState.PoweringUp => texts["ChargerPoweringUp"],
        ChargerState.Empty => texts["ChargerEmpty"],
        ChargerState.WaitingToCharge => texts["ChargerWaiting"],
        ChargerState.Charging => texts["ChargerCharging"],
        ChargerState.ChargedTo85 => texts["ChargerAbove", 85],
        ChargerState.ChargedTo90 => texts["ChargerAbove", 90],
        ChargerState.ChargedTo95 => texts["ChargerAbove", 95],
        ChargerState.ChargingSlowly => texts["ChargerSlow"],
        ChargerState.Charged => texts["ChargerFull"],
        ChargerState.Calibrating => texts["ChargerCalibrating"],
        ChargerState.CalibrationNeeded => texts["ChargerCalibrationNeeded"],
        ChargerState.BatteryIsOld => texts["ChargerBatteryOld"],
        ChargerState.Failed => texts["ChargerFailed"],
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
        LedState.CallHangTime => texts["StateCallHangTime"],
        LedState.DirectModeFree => texts["StateDirectModeFree"],
        LedState.OutOfService => texts["StateOutOfService"],
        LedState.TransmitProhibited => texts["StateTransmitProhibited"],
        LedState.BatteryWarning => texts["StateBatteryWarning"],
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
