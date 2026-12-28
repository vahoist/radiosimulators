using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Radios;

/// <summary>
/// The programmable buttons. "Ex guide" is the DP4401 Ex user guide, which describes the functions of a
/// conventional channel in more detail than the DP4400e guide.
/// </summary>
public sealed partial class Radio
{
    /// <summary>The manuals don't say how long the LED shows the battery level, so this time is ours.</summary>
    public static readonly TimeSpan BatteryCheckTime = TimeSpan.FromSeconds(3);

    /// <summary>How long the alarm waits for an answer, with all its retries. This time is ours.</summary>
    public static readonly TimeSpan EmergencyRetryTime = TimeSpan.FromSeconds(10);

    // Equal channels in two zones are still two channels, so they are compared by reference.
    private readonly Dictionary<Channel, PowerLevel> _changedPower = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Channel, Squelch> _changedSquelch = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<Channel> _talkaroundChannels = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<ControlKind, ButtonHold> _holds = [];
    private ITimer? _batteryTimer;
    private bool _scanSwitchedOn;

    public event Action<RadioTone>? ToneSounded;

    /// <summary>The radio says its zone and channel aloud.</summary>
    public event Action<Announcement>? Announced;

    /// <summary>The user can switch the tones off. The setting stays after the radio is off (Guide 5.8.5).</summary>
    public bool AreTonesOn { get; private set; }

    /// <summary>Guide 5.8.8</summary>
    public bool IsVoiceAnnouncementOn { get; private set; }

    public BatteryLevel Battery { get; private set; } = BatteryLevel.High;

    /// <summary>The LED shows the battery level now.</summary>
    public bool IsShowingBattery { get; private set; }

    /// <summary>Ex guide, Monitoring a Channel, p. 23</summary>
    public bool IsMonitoring { get; private set; }

    /// <summary>
    /// The radio scans the scan list of its channel. A transmission, a call or an open menu interrupts it
    /// (Ex guide, Scan, pp. 25–26; CPS 2.9.1.2).
    /// </summary>
    public bool IsScanning => _scanSwitchedOn && _reply is null && State == RadioState.Idle && !IsMonitoring && Channel?.ScanList is not null;

    /// <summary>The power on a channel in watts.</summary>
    public decimal WattsOf(Channel channel) =>
        Air.Range.WattsOf(Model.Bands, channel.Tetra?.Mode == TetraMode.Tmo ? 0 : TransmitFrequencyOf(channel), PowerOf(channel));

    public PowerLevel PowerOf(Channel channel) => _changedPower.GetValueOrDefault(channel, channel.Power);

    /// <summary>The squelch of an analogue channel.</summary>
    public Squelch SquelchOf(Channel channel) =>
        _changedSquelch.GetValueOrDefault(channel, channel.Analog?.Squelch ?? Squelch.Normal);

    /// <summary>The channel talks directly to other radios, without its repeater.</summary>
    public bool IsTalkaround(Channel channel) => _talkaroundChannels.Contains(channel);

    public void SetBattery(BatteryLevel level)
    {
        Battery = level;
        OnChanged();
    }

    /// <summary>Another radio or a dispatcher confirms the emergency alarm (Ex guide, p. 29).</summary>
    public void AcknowledgeEmergency()
    {
        _machine.Fire(Trigger.EmergencyAcknowledged);
        OnChanged();
    }

    private void PressProgrammableButton(ControlKind control)
    {
        if (!Enum.TryParse<ProgrammableButton>(control.ToString(), out var button)
            || !Configuration.Buttons.Functions.TryGetValue(button, out var functions))
        {
            return;
        }

        // P1 and P2 belong to the keypad. A lock that covers them too is our choice.
        if (IsKeypadLocked && control is (ControlKind.P1 or ControlKind.P2) && !UnlocksKeypad(functions))
        {
            Show(NoticeKind.KeypadLocked);
            return;
        }

        var timer = _clock.CreateTimer(
            _ => OnLongPress(control), null, Configuration.Buttons.LongPress, Timeout.InfiniteTimeSpan);
        _holds[control] = new(functions, _clock.GetTimestamp(), timer);
    }

    private static bool UnlocksKeypad(ButtonFunctions functions) =>
        functions.ShortPress == ButtonFunction.KeypadLock || functions.LongPress == ButtonFunction.KeypadLock;

    private void OnLongPress(ControlKind control)
    {
        var hold = _holds[control];
        hold.IsLong = true;
        if (hold.Functions.LongPress == ButtonFunction.Monitor)
        {
            // Monitoring lasts as long as the button is held.
            hold.IsMonitoring = SwitchMonitor(true);
        }
        else
        {
            Run(hold.Functions.LongPress);
        }
        OnChanged();
    }

    private void ReleaseProgrammableButton(ControlKind control)
    {
        if (!_holds.Remove(control, out var hold))
        {
            return;
        }

        hold.Timer.Dispose();
        if (hold.IsMonitoring)
        {
            IsMonitoring = false;
        }
        else if (!hold.IsLong && _clock.GetElapsedTime(hold.StartedAt) >= ShortestPress(hold.Functions.ShortPress))
        {
            Run(hold.Functions.ShortPress);
        }
    }

    /// <summary>CPS 2.6.1.2 sets how long a button must be held for an emergency.</summary>
    private TimeSpan ShortestPress(ButtonFunction function) =>
        function is ButtonFunction.EmergencyOn or ButtonFunction.EmergencyOff
            ? Configuration.Buttons.EmergencyShortPress
            : TimeSpan.Zero;

    private void ReleaseAllButtons()
    {
        foreach (var hold in _holds.Values)
        {
            hold.Timer.Dispose();
        }
        _holds.Clear();
    }

    private void Run(ButtonFunction function)
    {
        // The manuals don't describe the other functions during a transmission, so the radio ignores them.
        var isEmergency = function is ButtonFunction.EmergencyOn or ButtonFunction.EmergencyOff;
        if (function == ButtonFunction.Unassigned
            || !(isEmergency || State is RadioState.Idle or RadioState.Receiving or RadioState.Menu))
        {
            return;
        }

        switch (function)
        {
            case ButtonFunction.AllAlertTones:
                // The tone tells the new setting, so it sounds even when it switches the tones off.
                AreTonesOn = !AreTonesOn;
                ToneSounded?.Invoke(AreTonesOn ? RadioTone.Positive : RadioTone.Negative);
                break;
            case ButtonFunction.BatteryIndicator:
                ShowBattery();
                break;
            case ButtonFunction.ChannelAnnouncement:
                Announce();
                break;
            case ButtonFunction.ChannelDown:
                StepChannel(-1);
                break;
            case ButtonFunction.ChannelUp:
                StepChannel(1);
                break;
            case ButtonFunction.Contacts:
                OpenFeature(MenuItem.Contacts);
                break;
            case ButtonFunction.EmergencyOff:
                _machine.Fire(Trigger.StopEmergency);
                break;
            case ButtonFunction.EmergencyOn:
                StartEmergency();
                break;
            case ButtonFunction.HighLowPower:
                Confirm(SwitchToLowPower());
                break;
            case ButtonFunction.KeypadLock:
                SwitchKeypadLock();
                break;
            case ButtonFunction.Monitor:
                // Ex guide, Permanent Monitor, p. 23: the same tone sounds for on and off.
                var wasMonitoring = IsMonitoring;
                if (SwitchMonitor(!wasMonitoring) != wasMonitoring)
                {
                    Sound(RadioTone.Alert);
                }
                break;
            case ButtonFunction.RepeaterTalkaround:
                Confirm(SwitchToTalkaround());
                break;
            case ButtonFunction.Scan:
                SwitchScan();
                break;
            case ButtonFunction.SelectMode:
                Confirm(SelectMode(Channel?.Tetra?.Mode == TetraMode.Tmo ? TetraMode.Dmo : TetraMode.Tmo));
                break;
            case ButtonFunction.TightNormalSquelch:
                Confirm(SwitchToTightSquelch());
                break;
            case ButtonFunction.VoiceAnnouncement:
                IsVoiceAnnouncementOn = !IsVoiceAnnouncementOn;
                Confirm(IsVoiceAnnouncementOn);
                break;
            case ButtonFunction.ZoneDown:
                StepZone(-1);
                break;
            case ButtonFunction.ZoneSelection:
                OpenFeature(MenuItem.Zone);
                break;
            case ButtonFunction.ZoneToggle:
                SwitchZone();
                break;
            case ButtonFunction.ZoneUp:
                StepZone(1);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(function));
        }
    }

    /// <summary>A positive tone tells that the function is on, and a negative one that it is off or refused.</summary>
    private void Confirm(bool isOn) => Sound(isOn ? RadioTone.Positive : RadioTone.Negative);

    private void Sound(RadioTone tone)
    {
        if (AreTonesOn)
        {
            ToneSounded?.Invoke(tone);
        }
    }

    /// <summary>Keypad guide, p. 48; R7 guide, chapter 27.</summary>
    private void SwitchScan()
    {
        _scanSwitchedOn = !_scanSwitchedOn && Channel?.ScanList is not null;
        Confirm(_scanSwitchedOn);
        Show(_scanSwitchedOn ? NoticeKind.ScanOn : NoticeKind.ScanOff);
    }

    /// <summary>Guide 5.8.6: a positive tone means low power, and a negative one high power.</summary>
    private bool SwitchToLowPower()
    {
        if (Channel is null)
        {
            return false;
        }
        var power = PowerOf(Channel) == PowerLevel.High ? PowerLevel.Low : PowerLevel.High;
        _changedPower[Channel] = power;
        return power == PowerLevel.Low;
    }

    /// <summary>Ex guide, Squelch, p. 37. Only an analogue channel has squelch (CPS 2.46.1.14).</summary>
    private bool SwitchToTightSquelch()
    {
        if (Channel?.Analog is null)
        {
            return false;
        }
        var squelch = SquelchOf(Channel) == Squelch.Normal ? Squelch.Tight : Squelch.Normal;
        _changedSquelch[Channel] = squelch;
        return squelch == Squelch.Tight;
    }

    /// <summary>Ex guide, Talkaround, p. 22. The setting stays after the radio is off. CPS 2.46.1.22 allows it per channel.</summary>
    private bool SwitchToTalkaround() =>
        Channel is { AllowTalkaround: true } && !_talkaroundChannels.Remove(Channel) && _talkaroundChannels.Add(Channel);

    /// <summary>Guide 5.5.1: a positive tone means zone 2, and a negative one zone 1.</summary>
    private void SwitchZone()
    {
        var useSecond = Zone == Configuration.Zones[0] && Configuration.Zones.Count > 1;
        // The tone comes before the announcement of the new zone.
        Confirm(useSecond);
        SelectZone(useSecond ? 1 : 0);
    }

    /// <summary>The monitor works only on a channel with the Admit Criteria "Always" (CPS 2.6.2.1).</summary>
    /// <returns>Whether the radio monitors now.</returns>
    private bool SwitchMonitor(bool on)
    {
        IsMonitoring = on && State == RadioState.Idle && Channel is { AdmitCriteria: AdmitCriteria.Always };
        return IsMonitoring;
    }

    /// <summary>CPS 2.6.2.1, Battery Indicator</summary>
    private void ShowBattery()
    {
        StopShowingBattery();
        IsShowingBattery = true;
        _batteryTimer = _clock.CreateTimer(_ =>
        {
            StopShowingBattery();
            OnChanged();
        }, null, BatteryCheckTime, Timeout.InfiniteTimeSpan);
    }

    private void StopShowingBattery()
    {
        _batteryTimer?.Dispose();
        _batteryTimer = null;
        IsShowingBattery = false;
    }

    private void StartEmergency()
    {
        if (Channel is null or { RxOnly: true } || IsOutOfService)
        {
            Confirm(false);
            return;
        }
        // An emergency doesn't wait for a free channel (CPS 2.46.3.39).
        _machine.Fire(Trigger.StartEmergency);
    }

    private void Announce() => Announced?.Invoke(new(Zone, ChannelPosition, Channel));

    private sealed class ButtonHold(ButtonFunctions functions, long startedAt, ITimer timer)
    {
        public ButtonFunctions Functions => functions;

        public long StartedAt => startedAt;

        public ITimer Timer => timer;

        public bool IsLong { get; set; }

        /// <summary>This button switched the monitor on, so releasing it switches the monitor off.</summary>
        public bool IsMonitoring { get; set; }
    }
}
