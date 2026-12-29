using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using Stateless;

namespace RadioSimulator.Engine.Radios;

/// <summary>
/// One simulated radio. It behaves the same for every model: the model file says what the radio has,
/// and the configuration says how it is set up.
/// </summary>
/// <remarks>
/// "CPS" is the CPS 2.0 Online Help, MN006055A01-AB. "Guide" is the DP4400e user guide, 68012007022-GP.
/// "Keypad guide" is the DP4801 Ex full keypad user guide. "R7 guide" is the R7 user guide, MN007848A01-AL.
/// "Mobile guide" is the DM4000/DM4000e user guide, MN008320A01-AC.
/// "HP78X manual" is the HP78X user manual R2.0 of Hytera, "PT580H manual" the PT580H Plus user manual, and "F4 manual" the
/// PT580H Plus F4 owner's manual. "HM78X manual" is the HM78X user manual R2.0. What a Hytera radio does differently is in its model file.
/// </remarks>
public sealed partial class Radio : IDisposable
{
    /// <summary>The volume knob clicks to off at 0. The manuals don't give a number of steps, so this one is ours.</summary>
    public const int MaxVolume = 10;

    /// <summary>The manuals don't say how long the start takes, so this time is ours.</summary>
    public static readonly TimeSpan StartUpTime = TimeSpan.FromSeconds(2);

    /// <summary>Guide 5.7.22, CPS 2.4.15.1.</summary>
    public static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);

    /// <summary>The manuals don't say how long a repeater takes to wake up, so this time is ours.</summary>
    public static readonly TimeSpan RepeaterWakeTime = TimeSpan.FromSeconds(0.5);

    /// <summary>How long a press of the Smart Knob switches it to the channels (HP78X manual 4.5.1).</summary>
    public static readonly TimeSpan SmartKnobTime = TimeSpan.FromSeconds(5);

    /// <summary>PT580H manual, p. 5. The other Hytera manuals don't give a number, so it is the same for every radio.</summary>
    private const int PasswordAttempts = 3;

    private readonly TimeProvider _clock;
    private readonly StateMachine<RadioState, Trigger> _machine = new(RadioState.Off);
    private readonly HashSet<ControlKind> _pressed = [];

    /// <summary>Ends the current state. Only some states have one, and leaving the state stops it.</summary>
    private ITimer? _stateTimer;

    private DateTimeOffset _rekeyAllowedAt = DateTimeOffset.MinValue;
    private string? _password;
    private string _enteredPassword = "";
    private int _wrongPasswords;
    private bool _isLocked;

    /// <summary>The last call, which PTT answers during its hang time, or null.</summary>
    private Reply? _reply;

    private ITimer? _replyTimer;

    private ITimer? _powerTimer;
    private ITimer? _smartKnobTimer;
    private ITimer? _knobHoldTimer;

    /// <summary>The knob is pressed while it offers a channel, so letting it go selects this channel.</summary>
    private bool _knobSelects;

    /// <summary>PTT is held, but the radio doesn't transmit.</summary>
    private bool _isPttRefused;

    /// <param name="zoneIndex">The zone that is selected at the start.</param>
    /// <param name="channelPosition">The position of the channel knob at the start.</param>
    public Radio(
        RadioModel model, RadioConfiguration configuration, TimeProvider clock, int zoneIndex = 0, int channelPosition = 1)
    {
        Model = model;
        Configuration = configuration;
        AreTonesOn = configuration.General.AllTonesEnabled;
        IsNightModeOn = model is { Maker: Maker.Hytera, Technology: Technology.Dmr };
        _password = configuration.General.Password;
        IsVoiceAnnouncementOn = configuration.General.VoiceAnnouncementEnabled;
        Language = configuration.General.Language;
        _menuHangTime = configuration.Menu.HangTime;
        _clock = clock;
        // A radio with a volume knob gets its volume when the knob switches it on.
        Volume = model.PowerKey is null ? 0 : MaxVolume / 2;
        Zone = configuration.Zones[zoneIndex];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channelPosition, KnobPositions);
        ChannelPosition = channelPosition;
        ConfigureStates();
    }

    private enum Trigger
    {
        SwitchOn,
        SwitchOff,
        TimeUp,
        PasswordAccepted,
        PasswordsUsedUp,
        StartTransmitting,
        WakeRepeater,
        StopTransmitting,
        CallStarted,
        CallEnded,
        OpenMenu,
        CloseMenu,
        StartEmergency,
        StopEmergency,
        EmergencyAcknowledged,
    }

    /// <summary>Something that the user can see or hear may have changed.</summary>
    public event Action? Changed;

    public RadioModel Model { get; }

    public RadioConfiguration Configuration { get; }

    public RadioState State => _machine.State;

    public int Volume { get; private set; }

    public Zone Zone { get; private set; }

    /// <summary>
    /// How many channels the knob goes through. Without a display they are the positions of the knob, and with one
    /// they are the channels of the zone.
    /// </summary>
    public int KnobPositions => KnobPositionsOf(Model, Zone);

    public static int KnobPositionsOf(RadioModel model, Zone zone) =>
        model.Display is null ? model.Limits.ChannelsPerZone.Count : Math.Max(1, zone.Channels.Count);

    /// <summary>The position of the channel knob, starting at 1.</summary>
    public int ChannelPosition { get; private set; } = 1;

    /// <summary>The selected channel, or null when nothing is programmed at this knob position.</summary>
    public Channel? Channel => Zone.Channels.ElementAtOrDefault(ChannelPosition - 1);

    /// <summary>The channel that the radio uses now. A call that the scan found keeps its channel until its hang time ends.</summary>
    public Channel? ActiveChannel => _reply?.Channel ?? Channel;

    /// <summary>
    /// The channels where the radio can hear a call. While it scans, they are the selected channel and those of its scan
    /// list (CPS 2.49).
    /// </summary>
    public IReadOnlyList<Channel> ListeningChannels => ActiveChannel is not { } active ? []
        : !IsScanning ? [active]
        : [active, .. ScannedChannels().Where(channel => !ReferenceEquals(channel, active))];

    /// <summary>Asks the repeater of a channel, or the network of a talk group. Null means that nothing around the radio is simulated, so it can always transmit.</summary>
    public Func<Channel, Contact, RepeaterAnswer>? AskRepeater { get; set; }

    /// <summary>The current transmission, or null.</summary>
    public Transmission? Transmission { get; private set; }

    /// <summary>Why the last press of PTT was refused, or null. It stays until the next press, call or channel, so that the user can read it.</summary>
    public TransmitBlock? TransmitBlock { get; private set; }

    /// <summary>The call that the radio plays, or null.</summary>
    public IncomingCall? IncomingCall { get; private set; }

    public ChannelActivity ChannelActivity { get; private set; }

    /// <summary>How many digits of the password or PUK are entered.</summary>
    public int EnteredDigits => _enteredPassword.Length;

    /// <summary>The radio is on and past its start and its password.</summary>
    internal bool IsReady => State is not (RadioState.Off or RadioState.StartingUp or RadioState.Locked) && !IsEnteringCode;

    private bool IsEnteringCode => State is RadioState.EnteringPassword or RadioState.EnteringPuk or RadioState.ChoosingPassword;

    /// <summary>Whether a base station of the radio's TETRA network answers. A radio alone always has one, until the user takes it away.</summary>
    public bool HasNetwork { get; private set; } = true;

    /// <summary>The radio is in TMO, and no base station answers.</summary>
    public bool IsOutOfService => IsReady && !HasNetwork && Channel?.Tetra?.Mode == TetraMode.Tmo;

    /// <summary>The Smart Knob was pressed, so it changes the channel now, and not the volume.</summary>
    public bool IsSmartKnobOnChannels { get; private set; }

    /// <summary>
    /// The channel position that a knob offers after a hold, or null. The radio stays on its channel until the user
    /// selects the offered one (Mobile guide 9.3).
    /// </summary>
    public int? OfferedPosition { get; private set; }

    /// <summary>What a channel knob or a Smart Knob on the channels shows.</summary>
    public int KnobPosition => OfferedPosition ?? ChannelPosition;

    private bool OffersChannels => Model.SmartKnob is { ChannelsAfter: KnobPress.Hold };

    /// <summary>
    /// How many clicks the Smart Knob is to the right of its first position. The knob has no end positions,
    /// so it also turns when that changes nothing.
    /// </summary>
    public int SmartKnobClicks { get; private set; }

    /// <summary>Switches the radio on in the way that its model has.</summary>
    /// <param name="volume">For a radio that a knob switches on, more than 0.</param>
    public void SwitchOn(int volume)
    {
        TurnVolumeKnob(volume);
        if (Model.PowerKey is not null)
        {
            _machine.Fire(Trigger.SwitchOn);
            OnChanged();
        }
    }

    /// <summary>
    /// Changes the volume. On a radio without a power key, the first click switches it on, and 0 switches it off
    /// (Guide 2.8, 2.10).
    /// </summary>
    public void TurnVolumeKnob(int volume)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(volume);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(volume, MaxVolume);
        Volume = volume;
        if (Model.PowerKey is null)
        {
            _machine.Fire(volume == 0 ? Trigger.SwitchOff : Trigger.SwitchOn);
        }
        OnChanged();
    }

    /// <summary>Turns the Smart Knob by one click (HP78X manual 4.2 and 4.5.1).</summary>
    /// <param name="step">1 to the right, and -1 to the left.</param>
    public void TurnSmartKnob(int step)
    {
        SmartKnobClicks += step;
        _knobHoldTimer?.Dispose();
        _knobSelects = false;
        if (!IsReady)
        {
            OnChanged();
            return;
        }
        if (OfferedPosition is not null)
        {
            OfferChannel(step);
        }
        else if (IsSmartKnobOnChannels)
        {
            // The manual doesn't say what a turn does to the 5 seconds. Here they start again.
            StartSmartKnobTime();
            StepChannel(step);
        }
        else
        {
            TurnVolumeKnob(Math.Clamp(Volume + step, 0, MaxVolume));
        }
    }

    /// <summary>
    /// Whether the first channel comes after the last one. Without a display, the knob has a position for each channel
    /// and stops at both ends.
    /// </summary>
    public bool IsChannelKnobEndless => Model.Display is not null;

    /// <summary>How many clicks the channel knob is to the right of the place where it started.</summary>
    public int ChannelKnobClicks { get; private set; }

    /// <summary>Turns the channel knob by some clicks, as far as it goes.</summary>
    /// <param name="clicks">More than 0 to the right, and less than 0 to the left.</param>
    public void TurnChannelKnobBy(int clicks)
    {
        var position = IsChannelKnobEndless
            ? PositionAfter(clicks)
            : Math.Clamp(ChannelPosition + clicks, 1, KnobPositions);
        ChannelKnobClicks += IsChannelKnobEndless ? clicks : position - ChannelPosition;
        if (position == ChannelPosition)
        {
            OnChanged();
        }
        else
        {
            TurnChannelKnob(position);
        }
    }

    /// <summary>Turns the channel knob (Guide 5.5). The knob can turn at any time, even when the radio is off.</summary>
    public void TurnChannelKnob(int position)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(position, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(position, KnobPositions);
        if (position != ChannelPosition)
        {
            ChannelPosition = position;
            ChangeChannel();
            OnChanged();
        }
    }

    public void SelectZone(int index)
    {
        if (IsReady && Configuration.Zones[index] != Zone)
        {
            Zone = Configuration.Zones[index];
            // The manuals don't say which channel comes first in a zone that is shorter, so this choice is ours.
            ChannelPosition = Math.Min(ChannelPosition, KnobPositions);
            ChangeChannel();
            OnChanged();
        }
    }

    /// <summary>Changes between TMO and DMO. Every mode has its own folders of talk groups.</summary>
    /// <returns>Whether a folder has this mode. The manuals don't say which folder comes first, so this choice is ours.</returns>
    private bool SelectMode(TetraMode mode)
    {
        var folder = Configuration.Zones.ToList().FindIndex(zone => zone.Channels.FirstOrDefault()?.Tetra?.Mode == mode);
        if (folder < 0)
        {
            return false;
        }
        if (Channel?.Tetra?.Mode != mode)
        {
            SelectZone(folder);
        }
        return true;
    }

    public void Press(ControlKind control)
    {
        if (!Model.Has(control))
        {
            throw new ArgumentException($"The {Model.Name} has no {control}.", nameof(control));
        }
        if (!_pressed.Add(control))
        {
            return;
        }

        if (control == Model.PowerKey?.Control)
        {
            if ((State == RadioState.Off ? Model.PowerKey!.SwitchesOn : Model.PowerKey!.SwitchesOff) == KeyPress.ShortPress)
            {
                SwitchPower();
            }
            else
            {
                // The manuals say "long press" without a time, so it is the one of the other keys.
                _powerTimer = _clock.CreateTimer(
                    _ => SwitchPower(), null, Configuration.Buttons.LongPress, Timeout.InfiniteTimeSpan);
            }
        }

        if (control == ControlKind.Ptt)
        {
            PressPtt();
        }
        else if (State == RadioState.EnteringPassword)
        {
            EnterPasswordDigit(control);
        }
        else if (control == ControlKind.SmartKnob)
        {
            PressSmartKnob();
        }
        else if (State == RadioState.Menu && (control == ControlKind.P6 || (control == ControlKind.P2 && control == Model.PowerKey?.Control)))
        {
            // HP78X manual 2.1 and HM78X manual 2.1.1: this key is also the End key.
            CloseMenu();
        }
        else if (IsReady)
        {
            PressProgrammableButton(control);
        }
        OnChanged();
    }

    public void Release(ControlKind control)
    {
        if (!_pressed.Remove(control))
        {
            return;
        }

        if (control == Model.PowerKey?.Control)
        {
            _powerTimer?.Dispose();
        }
        if (control == ControlKind.Ptt)
        {
            _isPttRefused = false;
            _machine.Fire(Trigger.StopTransmitting);
        }
        else if (control == ControlKind.SmartKnob)
        {
            _knobHoldTimer?.Dispose();
            if (_knobSelects)
            {
                SelectOfferedChannel();
            }
        }
        else
        {
            ReleaseProgrammableButton(control);
        }
        OnChanged();
    }

    /// <summary>A call for this radio starts. The caller decides whether the radio can hear it.</summary>
    public void StartReceiving(IncomingCall call)
    {
        if (_machine.CanFire(Trigger.CallStarted))
        {
            _machine.Fire(Trigger.CallStarted);
            IncomingCall = call;
            Notice = null;
            TransmitBlock = null;
            LogIncomingCall(call);
            SetReply(call);
            if (call.IsEmergency)
            {
                ToneSounded?.Invoke(RadioTone.EmergencyReceived);
            }
            OnChanged();
        }
    }

    public void StopReceiving()
    {
        var wasPrivate = IncomingCall is { CallType: CallType.Private };
        StartReplyTime(isScanned: IncomingCall?.Channel is not null);
        _machine.Fire(Trigger.CallEnded);
        if (wasPrivate)
        {
            // Keypad guide, p. 25: a short tone sounds, and the display shows "Call Ended".
            Sound(RadioTone.Alert);
            Show(NoticeKind.CallEnded);
        }
        OnChanged();
    }

    /// <summary>The network ends the call of this radio. The user must release PTT.</summary>
    public void StopTransmission()
    {
        if (State is RadioState.Transmitting or RadioState.SendingEmergency)
        {
            _machine.Fire(Trigger.TimeUp);
            OnChanged();
        }
    }

    /// <summary>Tells the radio whether a base station of its network answers.</summary>
    public void SetNetwork(bool hasNetwork)
    {
        HasNetwork = hasNetwork;
        OnChanged();
    }

    /// <summary>Tells the radio about a signal that it detects but doesn't play.</summary>
    public void SetChannelActivity(ChannelActivity activity)
    {
        ChannelActivity = activity;
        OnChanged();
    }

    /// <summary>Opens the menu of a model that has one. It closes by itself after the menu hang time (CPS 2.9.1.2).</summary>
    public void OpenMenu()
    {
        if (VisibleMenu.Count > 0)
        {
            Open(MainMenu());
            OnChanged();
        }
    }

    public void CloseMenu()
    {
        _machine.Fire(Trigger.CloseMenu);
        OnChanged();
    }

    public void Dispose()
    {
        StopStateTimer();
        StopShowingBattery();
        ReleaseAllButtons();
        StopKeys();
        StopSmartKnobTime();
        ForgetReply();
        _powerTimer?.Dispose();
    }

    private void SwitchPower()
    {
        _machine.Fire(State == RadioState.Off ? Trigger.SwitchOn : Trigger.SwitchOff);
        OnChanged();
    }

    private void PressSmartKnob()
    {
        if (!OffersChannels)
        {
            if (IsReady)
            {
                StartSmartKnobTime();
            }
        }
        else if (OfferedPosition is not null)
        {
            _knobSelects = true;
        }
        else if (State == RadioState.Idle)
        {
            _knobHoldTimer = _clock.CreateTimer(_ =>
            {
                if (State == RadioState.Idle)
                {
                    OfferChannel(0);
                    OnChanged();
                }
            }, null, Configuration.Buttons.LongPress, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Mobile guide 9.3: the user can take the time of the menu timer to choose.</summary>
    private void OfferChannel(int step)
    {
        var position = ((KnobPosition - 1 + step) % KnobPositions + KnobPositions) % KnobPositions + 1;
        StopSmartKnobTime();
        Dial("");
        IsSmartKnobOnChannels = true;
        OfferedPosition = position;
        _smartKnobTimer = _clock.CreateTimer(_ =>
        {
            StopSmartKnobTime();
            OnChanged();
        }, null, _menuHangTime ?? Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void SelectOfferedChannel()
    {
        var position = OfferedPosition;
        StopSmartKnobTime();
        if (position is not null)
        {
            TurnChannelKnob(position.Value);
        }
    }

    private void StartSmartKnobTime()
    {
        StopSmartKnobTime();
        IsSmartKnobOnChannels = true;
        _smartKnobTimer = _clock.CreateTimer(_ =>
        {
            StopSmartKnobTime();
            OnChanged();
        }, null, SmartKnobTime, Timeout.InfiniteTimeSpan);
    }

    private void StopSmartKnobTime()
    {
        _smartKnobTimer?.Dispose();
        _knobHoldTimer?.Dispose();
        _knobSelects = false;
        IsSmartKnobOnChannels = false;
        OfferedPosition = null;
    }

    /// <summary>After the last channel comes the first one.</summary>
    private void StepChannel(int step) => TurnChannelKnob(PositionAfter(step));

    /// <summary>The position some clicks away, when the first one comes after the last one.</summary>
    private int PositionAfter(int clicks) => ((ChannelPosition - 1 + clicks) % KnobPositions + KnobPositions) % KnobPositions + 1;

    private void StepZone(int step)
    {
        var count = Configuration.Zones.Count;
        SelectZone((Configuration.Zones.ToList().IndexOf(Zone) + step + count) % count);
    }

    private void PressPtt()
    {
        if (!IsReady || State == RadioState.SendingEmergency)
        {
            return;
        }

        TransmitBlock = FindTransmitBlock();
        _isPttRefused = TransmitBlock is not null;
        if (TransmitBlock is null)
        {
            var channel = ActiveChannel!;
            Transmission = new(channel, TransmitFrequencyOf(channel), PowerOf(channel), CalledContact(channel));
            Dial("");
            LogOutgoingCall(Transmission.Contact);
            var mustWake = UsesRepeater(channel) && AskRepeater?.Invoke(channel, Transmission.Contact!) == RepeaterAnswer.Asleep;
            _machine.Fire(mustWake ? Trigger.WakeRepeater : Trigger.StartTransmitting);
        }
    }

    /// <summary>The repeater had time to wake up. If it still doesn't answer, the user can't talk.</summary>
    private RadioState StateAfterWaking() =>
        AskRepeater?.Invoke(Transmission!.Channel, Transmission.Contact!) == RepeaterAnswer.Ready ? RadioState.Transmitting : RadioState.Idle;

    /// <summary>Talkaround transmits with the receive settings (CPS 2.46.1.22).</summary>
    internal decimal TransmitFrequencyOf(Channel channel) =>
        IsTalkaround(channel) ? channel.RxFrequencyMhz : channel.TxFrequencyMhz;

    /// <summary>A digital channel with two frequencies expects a repeater (CPS 2.46.1.22 and 2.46.1.47).</summary>
    internal bool UsesRepeater(Channel channel) =>
        channel.Digital is not null && channel.RxFrequencyMhz != channel.TxFrequencyMhz && !IsTalkaround(channel);

    private IEnumerable<Channel> ScannedChannels() =>
        (Configuration.ScanLists.FirstOrDefault(list => list.Name == Channel?.ScanList)?.Channels ?? [])
            .Select(member => Configuration.Zones.First(zone => zone.Name == member.Zone)
                .Channels.First(channel => channel.Name == member.Channel));

    /// <summary>PTT answers the caller of a private call and the group of a group call (CPS 2.4.1.21 and 2.4.1.22).</summary>
    private void SetReply(IncomingCall call)
    {
        ForgetReply();
        var channel = call.Channel ?? Channel!;
        Contact? contact = call switch
        {
            { CallType: CallType.Group, GroupId: { } id } => ContactWith(CallType.Group, id),
            { CallType: CallType.Private, CallerId: { } id } => ContactWith(CallType.Private, id),
            _ => null,
        };
        if (contact is not null || call.Channel is not null)
        {
            _reply = new(channel, contact);
        }
    }

    private Contact ContactWith(CallType type, int id) =>
        Configuration.Contacts.FirstOrDefault(contact => contact.CallType == type && contact.CallId == id)
        ?? new(id.ToString(), type, id);

    /// <summary>The hang time of a scanned call is the one of the scan list (CPS 2.49.1.1).</summary>
    private void StartReplyTime(bool isScanned)
    {
        if (_reply is null)
        {
            return;
        }
        var scanTime = Configuration.ScanLists.FirstOrDefault(list => list.Name == Channel?.ScanList)?.HangTime;
        var time = isScanned && scanTime is { } hangTime ? hangTime
            : _reply.Contact?.CallType == CallType.Private ? Configuration.General.PrivateCallHangTime
            : Configuration.General.GroupCallHangTime;
        _replyTimer?.Dispose();
        _replyTimer = _clock.CreateTimer(_ =>
        {
            MissUnansweredCall();
            ForgetReply();
            OnChanged();
        }, null, time, Timeout.InfiniteTimeSpan);
    }

    private void ForgetReply()
    {
        _replyTimer?.Dispose();
        _reply = null;
    }

    private sealed record Reply(Channel Channel, Contact? Contact);

    private TransmitBlock? FindTransmitBlock()
    {
        // Guide 5.5.2: the radio doesn't operate on an unprogrammed channel.
        if (ActiveChannel is not { } channel)
        {
            return Radios.TransmitBlock.UnprogrammedChannel;
        }
        // CPS 2.46.1.39
        if (channel.RxOnly)
        {
            return Radios.TransmitBlock.ReceiveOnlyChannel;
        }
        // CPS 2.46.3.46
        if (channel.Analog is null && CalledContact(channel) is null)
        {
            return Radios.TransmitBlock.NoContact;
        }
        // F4 manual, p. 18: in TMO, a radio needs the network.
        if (IsOutOfService)
        {
            return Radios.TransmitBlock.NoNetwork;
        }
        // CPS 2.46.3.38
        if (_clock.GetUtcNow() < _rekeyAllowedAt)
        {
            return Radios.TransmitBlock.RekeyDelay;
        }
        // CPS 2.46.3.50: this criterion replaces the other one during a call that the radio plays.
        var isAllowedInCall = IncomingCall is not null && channel.Digital?.InCallCriteria == InCallCriteria.Always;
        if (!isAllowedInCall && !IsAdmitted(channel.AdmitCriteria))
        {
            return Radios.TransmitBlock.ChannelBusy;
        }
        return UsesRepeater(channel) ? AskRepeater?.Invoke(channel, CalledContact(channel)!) switch
        {
            RepeaterAnswer.None => Radios.TransmitBlock.NoRepeater,
            RepeaterAnswer.SlotBusy => Radios.TransmitBlock.SlotBusy,
            _ => null,
        }
        : channel.Tetra?.Mode == TetraMode.Tmo && AskRepeater?.Invoke(channel, CalledContact(channel)!) == RepeaterAnswer.SlotBusy
            ? Radios.TransmitBlock.NetworkBusy
            : null;
    }

    /// <summary>CPS 2.46.3.39</summary>
    private bool IsAdmitted(AdmitCriteria criteria) => criteria switch
    {
        AdmitCriteria.Always => true,
        AdmitCriteria.ChannelFree => IncomingCall is null && ChannelActivity == ChannelActivity.None,
        // A group call that is already in progress doesn't stop the user from talking.
        AdmitCriteria.ColorCodeFree => IncomingCall is null or { CallType: CallType.Group }
            && ChannelActivity != ChannelActivity.SameColorCode,
        // The radio plays only calls with the correct PL, so they don't stop the user either.
        AdmitCriteria.CorrectPl => ChannelActivity == ChannelActivity.None,
        _ => throw new ArgumentOutOfRangeException(nameof(criteria)),
    };

    /// <summary>
    /// PTT calls the contact that is marked in the menu (Keypad guide, p. 50), or the typed number (F4 manual, p. 19). Otherwise it answers the last call during its
    /// hang time, and then it calls the contact of the channel.
    /// </summary>
    private Contact? CalledContact(Channel channel) =>
        (channel.Analog is not null ? null : SelectedContact ?? DialedContact ?? _reply?.Contact) ?? ContactOf(channel);

    private Contact? DialedContact => DialedNumber.Length > 0 && Model.Has(Shortcut.IndividualDial)
        ? ContactWith(CallType.Private, int.Parse(DialedNumber)) : null;

    internal Contact? ContactOf(Channel channel) =>
        Configuration.Contacts.FirstOrDefault(contact => contact.Name == (channel.Digital?.Contact ?? channel.Tetra?.Contact));

    /// <summary>PT580H manual, pp. 6–7: in TMO, an emergency call can go to its own contact. In DMO, it goes to the group.</summary>
    internal Contact? EmergencyContactOf(Channel channel) =>
        (channel.Tetra?.Mode == TetraMode.Tmo
            ? Configuration.Contacts.FirstOrDefault(contact => contact.Name == Configuration.Tetra?.EmergencyContact) : null)
        ?? ContactOf(channel);

    /// <summary>The knob gives the first digit, and side buttons 1–3 the other three (Guide 5.7.22, CPS 2.4.15.2).</summary>
    private void EnterPasswordDigit(ControlKind control)
    {
        if (Model.PasswordEntry?.Method != PasswordMethod.KnobAndSideButtons
            || control is not (ControlKind.Side1 or ControlKind.Side2 or ControlKind.Side3))
        {
            return;
        }
        if (_enteredPassword.Length == 0)
        {
            // Position 10 is 0. Higher positions aren't digits.
            if (ChannelPosition > 10)
            {
                return;
            }
            _enteredPassword = (ChannelPosition % 10).ToString();
        }

        Sound(RadioTone.Positive);
        _enteredPassword += control - ControlKind.Side1 + 1;
        if (_enteredPassword.Length == 4)
        {
            CheckPassword();
        }
    }

    private void CheckPassword()
    {
        var entered = _enteredPassword;
        _enteredPassword = "";
        if (State == RadioState.EnteringPuk)
        {
            if (entered == Configuration.Tetra?.Puk)
            {
                _machine.Fire(Trigger.PasswordAccepted);
            }
            else
            {
                Sound(RadioTone.Negative);
                Show(NoticeKind.WrongPuk);
            }
        }
        else if (State == RadioState.ChoosingPassword)
        {
            _password = entered;
            _isLocked = false;
            _wrongPasswords = 0;
            _machine.Fire(Trigger.PasswordAccepted);
        }
        else if (entered == _password)
        {
            _wrongPasswords = 0;
            _machine.Fire(Trigger.PasswordAccepted);
        }
        else if (++_wrongPasswords == PasswordAttempts)
        {
            _machine.Fire(Trigger.PasswordsUsedUp);
        }
        else if (Model.Display is not null)
        {
            // R7 guide 11.11.1
            Sound(RadioTone.Negative);
            Show(NoticeKind.WrongPassword);
        }
    }

    private RadioState StateAfterWrongPasswords =>
        Model.PasswordEntry!.AfterWrongPasswords == AfterWrongPasswords.Puk ? RadioState.EnteringPuk : RadioState.Locked;

    private void ChangeChannel()
    {
        ChannelActivity = ChannelActivity.None;
        IsMonitoring = false;
        if (OffersChannels)
        {
            // A button can change the zone or channel in the meantime.
            StopSmartKnobTime();
        }
        MissUnansweredCall();
        ForgetReply();
        TransmitBlock = null;
        _machine.Fire(Trigger.CallEnded);
        // Guide 5.8.8: the radio says the zone or channel that the user has just selected.
        if (IsReady && IsVoiceAnnouncementOn)
        {
            Announce();
        }
    }

    /// <param name="duration">Null keeps the radio in the state until the user leaves it.</param>
    private void StartStateTimer(TimeSpan? duration)
    {
        if (duration is { } time)
        {
            _stateTimer = _clock.CreateTimer(_ => OnTimeUp(), null, time, Timeout.InfiniteTimeSpan);
        }
    }

    private void StopStateTimer()
    {
        _stateTimer?.Dispose();
        _stateTimer = null;
    }

    private void OnTimeUp()
    {
        _machine.Fire(Trigger.TimeUp);
        OnChanged();
    }

    private void OnChanged() => Changed?.Invoke();

    private void ConfigureStates()
    {
        // Many controls do nothing in some states, as on the real radio.
        _machine.OnUnhandledTrigger((_, _) => { });
        _machine.OnTransitioned(_ => StopStateTimer());

        _machine.Configure(RadioState.Off)
            .OnEntry(() =>
            {
                ChannelActivity = ChannelActivity.None;
                IsMonitoring = false;
                StopShowingBattery();
                ReleaseAllButtons();
                StopKeys();
                StopSmartKnobTime();
                ForgetReply();
                _isPttRefused = false;
                TransmitBlock = null;
            })
            .Permit(Trigger.SwitchOn, RadioState.StartingUp);

        // Turning the radio off and on doesn't shorten the lock. It starts the 15 minutes again (Guide 5.7.22.2).
        _machine.Configure(RadioState.StartingUp)
            .OnEntry(() => StartStateTimer(StartUpTime))
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .PermitDynamic(Trigger.TimeUp, () =>
                _isLocked ? StateAfterWrongPasswords
                : _password is null ? RadioState.Idle
                : RadioState.EnteringPassword);

        _machine.Configure(RadioState.EnteringPassword)
            .OnEntry(transition =>
            {
                _enteredPassword = "";
                if (transition.Source == RadioState.Locked)
                {
                    _isLocked = false;
                    _wrongPasswords = 0;
                }
            })
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.PasswordAccepted, RadioState.Idle)
            .PermitDynamic(Trigger.PasswordsUsedUp, () => StateAfterWrongPasswords);

        // PT580H manual, p. 5. The manual gives no limit for wrong PUKs, so here the user can try again.
        _machine.Configure(RadioState.EnteringPuk)
            .OnEntry(() =>
            {
                _isLocked = true;
                _enteredPassword = "";
                Sound(RadioTone.Alert);
            })
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.PasswordAccepted, RadioState.ChoosingPassword);

        _machine.Configure(RadioState.ChoosingPassword)
            .OnEntry(() => _enteredPassword = "")
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.PasswordAccepted, RadioState.Idle);

        _machine.Configure(RadioState.Locked)
            .OnEntry(() =>
            {
                _isLocked = true;
                Sound(RadioTone.Alert);
                StartStateTimer(Model.PasswordEntry!.AfterWrongPasswords == AfterWrongPasswords.Wait ? LockTime : null);
            })
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.TimeUp, RadioState.EnteringPassword);

        _machine.Configure(RadioState.Idle)
            .OnEntry(transition =>
            {
                // A radio with a password powers up after the correct one (Guide 5.7.22.1).
                if (IsPowerUpToneOn && transition.Source is (RadioState.StartingUp or RadioState.EnteringPassword or RadioState.ChoosingPassword))
                {
                    Sound(RadioTone.PowerUp);
                }
            })
            // The monitor stays on while the radio plays what it hears.
            .OnExit(transition =>
            {
                IsMonitoring &= transition.Destination == RadioState.Receiving;
                if (OffersChannels)
                {
                    StopSmartKnobTime();
                }
            })
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.StartTransmitting, RadioState.Transmitting)
            .Permit(Trigger.WakeRepeater, RadioState.WakingRepeater)
            .Permit(Trigger.CallStarted, RadioState.Receiving)
            .Permit(Trigger.StartEmergency, RadioState.SendingEmergency)
            .Permit(Trigger.OpenMenu, RadioState.Menu);

        _machine.Configure(RadioState.WakingRepeater)
            .OnEntry(() => StartStateTimer(RepeaterWakeTime))
            .OnExit(transition =>
            {
                if (transition.Destination == RadioState.Transmitting)
                {
                    return;
                }
                Transmission = null;
                if (transition.Trigger == Trigger.TimeUp)
                {
                    TransmitBlock = Radios.TransmitBlock.NoRepeater;
                    _isPttRefused = true;
                }
            })
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.StopTransmitting, RadioState.Idle)
            .Permit(Trigger.StartEmergency, RadioState.SendingEmergency)
            .PermitDynamic(Trigger.TimeUp, StateAfterWaking);

        _machine.Configure(RadioState.Transmitting)
            .OnEntry(() =>
            {
                StartStateTimer(Transmission!.Channel.TimeOutTimer);
                if (HasTalkPermitTone(Transmission.Channel))
                {
                    Sound(RadioTone.TalkPermit);
                }
            })
            .OnExit(transition =>
            {
                if (transition.Trigger == Trigger.TimeUp)
                {
                    _rekeyAllowedAt = _clock.GetUtcNow() + Transmission!.Channel.RekeyDelay;
                    _isPttRefused = true;
                }
                // During the hang time, PTT continues the same call (CPS 2.4.1.21 and 2.4.1.22).
                if (Transmission!.Contact is { CallType: not CallType.All } contact)
                {
                    ForgetReply();
                    _reply = new(Transmission.Channel, contact);
                    StartReplyTime(isScanned: false);
                }
                Transmission = null;
            })
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.StartEmergency, RadioState.SendingEmergency)
            .Permit(Trigger.StopTransmitting, RadioState.Idle)
            .Permit(Trigger.TimeUp, RadioState.Idle);

        _machine.Configure(RadioState.Receiving)
            .OnExit(transition =>
            {
                IncomingCall = null;
                IsMonitoring &= transition.Destination is RadioState.Idle or RadioState.Receiving;
            })
            .PermitReentry(Trigger.CallStarted)
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.CallEnded, RadioState.Idle)
            .Permit(Trigger.StartEmergency, RadioState.SendingEmergency)
            .Permit(Trigger.WakeRepeater, RadioState.WakingRepeater)
            .Permit(Trigger.StartTransmitting, RadioState.Transmitting);

        // Ex guide, Emergency Operation, pp. 28–32: a regular alarm without a call.
        _machine.Configure(RadioState.SendingEmergency)
            .OnEntry(() => StartStateTimer(EmergencyRetryTime))
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.StopEmergency, RadioState.Idle)
            .OnExit(transition =>
            {
                // Ex guide, p. 29: a tone tells whether somebody received the alarm.
                if (transition.Trigger == Trigger.EmergencyAcknowledged)
                {
                    Sound(RadioTone.EmergencyAcknowledged);
                }
                else if (transition.Trigger == Trigger.TimeUp)
                {
                    Sound(RadioTone.Negative);
                }
            })
            .Permit(Trigger.EmergencyAcknowledged, RadioState.Idle)
            .Permit(Trigger.TimeUp, RadioState.Idle);

        _machine.Configure(RadioState.Menu)
            .OnEntry(() => StartStateTimer(_menuHangTime))
            .OnExit(_screens.Clear)
            .Permit(Trigger.SwitchOff, RadioState.Off)
            .Permit(Trigger.CloseMenu, RadioState.Idle)
            .Permit(Trigger.TimeUp, RadioState.Idle)
            .Permit(Trigger.CallStarted, RadioState.Receiving)
            .Permit(Trigger.StartEmergency, RadioState.SendingEmergency)
            .Permit(Trigger.WakeRepeater, RadioState.WakingRepeater)
            .Permit(Trigger.StartTransmitting, RadioState.Transmitting);
    }
}
