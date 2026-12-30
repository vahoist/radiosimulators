using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Radios;

/// <summary>The LED and the tones that last as long as a state does.</summary>
public sealed partial class Radio
{
    /// <summary>What the LED shows now, or null when it is dark. The model file gives its colour and pattern.</summary>
    public LedRule? Led => IsLedOn ? LedStates().Select(Model.LedFor).FirstOrDefault(rule => rule is not null) : null;

    /// <summary>The tones that a radio of this model can make.</summary>
    public static IReadOnlyList<RadioTone> TonesOf(RadioModel model) =>
        [.. Enum.GetValues<RadioTone>().Where(tone => tone switch
        {
            RadioTone.Key => model.Has(ControlKind.MenuKeys) || model.Has(ControlKind.Keypad),
            RadioTone.PasswordPrompt => model.PasswordEntry is not null,
            _ => true,
        })];

    /// <summary>A tone that sounds until the situation changes, or null.</summary>
    public RadioTone? ContinuousTone => !AreTonesOn ? null : State switch
    {
        // Guide 5.7.22.1
        RadioState.EnteringPassword when EnteredDigits == 0 => RadioTone.PasswordPrompt,
        // Ex guide, p. 9: the tone tells the user to release PTT.
        _ when _isPttRefused => RadioTone.TalkProhibit,
        _ => null,
    };

    /// <summary>
    /// What the LED could show now, with the most important state first. A radio whose manual doesn't list a state shows
    /// the next one.
    /// </summary>
    private IEnumerable<LedState> LedStates()
    {
        switch (State)
        {
            case RadioState.Off:
                break;
            case RadioState.EnteringPassword:
                if (Notice?.Kind == NoticeKind.WrongPassword)
                {
                    yield return LedState.WrongPassword;
                }
                break;
            case RadioState.StartingUp:
                yield return LedState.PoweringUp;
                break;
            case RadioState.Locked:
                yield return LedState.Locked;
                break;
            case RadioState.SendingEmergency:
                yield return LedState.SendingAlertOrEmergency;
                yield return LedState.Transmitting;
                break;
            // The radio already transmits when it wakes a repeater.
            case RadioState.Transmitting or RadioState.WakingRepeater:
                if (Battery == BatteryLevel.Low)
                {
                    yield return LedState.TransmittingOnLowBattery;
                }
                yield return LedState.Transmitting;
                break;
            case RadioState.Receiving:
                if (IncomingCall!.IsEmergency)
                {
                    yield return LedState.ReceivingEmergency;
                }
                else if (IncomingCall.IsEncrypted)
                {
                    yield return LedState.ReceivingEncryptedCall;
                }
                yield return LedState.ReceivingCall;
                break;
            default:
                if (IsShowingBattery)
                {
                    yield return Battery switch
                    {
                        BatteryLevel.High => LedState.BatteryHigh,
                        BatteryLevel.Fair => LedState.BatteryFair,
                        _ => LedState.BatteryLow,
                    };
                }
                if (ChannelActivity != ChannelActivity.None)
                {
                    yield return LedState.ChannelActivity;
                }
                if (_reply is not null)
                {
                    yield return LedState.CallHangTime;
                }
                if (IsMonitoring)
                {
                    yield return LedState.Monitoring;
                }
                if (IsScanning)
                {
                    yield return LedState.Scanning;
                }
                break;
        }
    }

    /// <summary>CPS 2.4.11.8</summary>
    private bool HasTalkPermitTone(Channel channel) => IsTalkPermitToneOn && Configuration.General.TalkPermitTone switch
    {
        TalkPermitTone.AnalogAndDigital => true,
        TalkPermitTone.Analog => channel.Analog is not null,
        TalkPermitTone.Digital => channel.Digital is not null,
        _ => false,
    };
}
