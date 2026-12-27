using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Radios;

/// <summary>The LED and the tones that last as long as a state does.</summary>
public sealed partial class Radio
{
    /// <summary>What the LED shows now, or null when it is dark. The model file gives its colour and pattern.</summary>
    public LedRule? Led => IsLedOn && LedState is { } state ? Model.LedFor(state) : null;

    /// <summary>A tone that sounds until the situation changes, or null.</summary>
    public RadioTone? ContinuousTone => !AreTonesOn ? null : State switch
    {
        // Guide 5.7.22.1
        RadioState.EnteringPassword when EnteredDigits == 0 => RadioTone.PasswordPrompt,
        // Ex guide, p. 9: the tone tells the user to release PTT.
        _ when _isPttRefused => RadioTone.TalkProhibit,
        _ => null,
    };

    private LedState? LedState => State switch
    {
        RadioState.EnteringPassword when Notice?.Kind == NoticeKind.WrongPassword => Models.LedState.WrongPassword,
        RadioState.Off or RadioState.EnteringPassword => null,
        RadioState.StartingUp => Models.LedState.PoweringUp,
        RadioState.Locked => Models.LedState.Locked,
        RadioState.SendingEmergency => Models.LedState.SendingAlertOrEmergency,
        RadioState.Transmitting when Battery == BatteryLevel.Low => Models.LedState.TransmittingOnLowBattery,
        // The radio already transmits when it wakes a repeater.
        RadioState.Transmitting or RadioState.WakingRepeater => Models.LedState.Transmitting,
        RadioState.Receiving when IncomingCall is { IsEmergency: true } => Models.LedState.ReceivingEmergency,
        RadioState.Receiving when IncomingCall is { IsEncrypted: true } => Models.LedState.ReceivingEncryptedCall,
        RadioState.Receiving => Models.LedState.ReceivingCall,
        _ when IsShowingBattery => Battery switch
        {
            BatteryLevel.High => Models.LedState.BatteryHigh,
            BatteryLevel.Fair => Models.LedState.BatteryFair,
            _ => Models.LedState.BatteryLow,
        },
        _ when ChannelActivity != ChannelActivity.None => Models.LedState.ChannelActivity,
        // Not every radio shows this, and the others must still show their next state.
        _ when _reply is not null && Model.LedFor(Models.LedState.CallHangTime) is not null => Models.LedState.CallHangTime,
        _ when IsMonitoring => Models.LedState.Monitoring,
        _ when IsScanning => Models.LedState.Scanning,
        _ => null,
    };

    /// <summary>CPS 2.4.11.8</summary>
    private bool HasTalkPermitTone(Channel channel) => IsTalkPermitToneOn && Configuration.General.TalkPermitTone switch
    {
        TalkPermitTone.AnalogAndDigital => true,
        TalkPermitTone.Analog => channel.Analog is not null,
        TalkPermitTone.Digital => channel.Digital is not null,
        _ => false,
    };
}
