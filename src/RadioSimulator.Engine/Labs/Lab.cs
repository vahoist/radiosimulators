using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Labs;

/// <summary>Several radios that share the air. After every change it decides again who hears whom.</summary>
public sealed partial class Lab(TimeProvider clock) : IDisposable
{
    /// <summary>How long an alarm sounds before the first radio that hears it confirms it. The time is ours.</summary>
    public static readonly TimeSpan AlarmTime = TimeSpan.FromSeconds(3);

    /// <summary>More radios don't fit on the screen of a student.</summary>
    public const int MaxRadios = 8;

    public const int MaxRepeaters = 2;

    /// <summary>The size of the map in kilometres.</summary>
    public static readonly Position MapSize = new(20, 12);

    // Far enough apart that their labels on the map can be read. The first three radios hear each other well.
    private static readonly Position[] RadioPlaces =
        [new(10, 6), new(8.6, 4.4), new(11.4, 4.4), new(8.6, 7.6), new(11.4, 7.6), new(7.2, 6), new(12.8, 6), new(10, 9.2)];
    private static readonly Position[] RepeaterPlaces = [new(10, 1.5), new(15, 1.5)];

    private readonly List<LabRadio> _radios = [];
    private readonly List<LabRepeater> _repeaters = [];

    /// <summary>The transmissions of this moment, by their caller.</summary>
    private readonly Dictionary<LabRadio, LabCall> _calls = [];

    private readonly Dictionary<LabRadio, ITimer> _alarms = [];
    private IReadOnlyList<object?> _scene = [];
    private int _lastId;
    private bool _isUpdating;
    private bool _mustRepeat;

    /// <summary>Something that the user can see may have changed.</summary>
    public event Action? Changed;

    public IReadOnlyList<LabRadio> Radios => _radios;

    public IReadOnlyList<LabRepeater> Repeaters => _repeaters;

    /// <summary>The radios, the repeaters and the base stations.</summary>
    public IEnumerable<ILabStation> Stations => [.. _radios, .. _repeaters, .. _baseStations];

    /// <summary>The newest transmission, which can already be over, or null.</summary>
    public LabCall? LastCall { get; private set; }

    /// <summary>The calls to show on the map: those of this moment, or else the last one while its result is still true.</summary>
    public IReadOnlyList<LabCall> ShownCalls =>
        _calls.Count > 0 ? [.. _calls.Values] : LastCall is { IsCurrent: true } last ? [last] : [];

    public QualityRules Rules { get; } = QualityRules.Default;

    public LabRadio AddRadio(string name, Position position, RadioModel model, Codeplug codeplug) =>
        AddRadio(new(name, model, position, IsOn: false, Volume: 0, ZoneIndex: 0, ChannelPosition: 1, codeplug));

    private LabRadio AddRadio(SavedRadio saved)
    {
        var radio = new LabRadio(
            ++_lastId, saved.Name, saved.Position,
            new Radio(saved.Model, saved.Codeplug.Configuration, clock, saved.ZoneIndex, saved.ChannelPosition), saved.Codeplug);
        SetPower(radio.Radio, saved.IsOn, saved.Volume);
        _radios.Add(radio);
        Connect(radio);
        Update();
        return radio;
    }

    /// <summary>Replaces everything in the lab with a saved one.</summary>
    public void Open(LabFile file)
    {
        foreach (var radio in _radios.ToList())
        {
            Remove(radio);
        }
        foreach (var repeater in _repeaters.ToList())
        {
            Remove(repeater);
        }
        foreach (var station in _baseStations.ToList())
        {
            Remove(station);
        }
        foreach (var saved in file.Radios)
        {
            AddRadio(saved);
        }
        foreach (var saved in file.Repeaters)
        {
            AddRepeater(saved.Name, saved.Position, saved.Model, saved.Codeplug, saved.IsOn);
        }
        foreach (var saved in file.BaseStations)
        {
            AddBaseStation(saved.Name, saved.Position, saved.Codeplug, saved.IsOn);
        }
    }

    public LabRepeater AddRepeater(string name, Position position, RepeaterModel model, RepeaterCodeplug codeplug, bool isOn)
    {
        var repeater = new LabRepeater(++_lastId, name, position, new Repeater(model, codeplug.Configuration, clock), codeplug);
        _repeaters.Add(repeater);
        repeater.Repeater.Changed += Update;
        repeater.Repeater.Switch(isOn);
        Update();
        return repeater;
    }

    /// <summary>Adds a repeater with a sample configuration and a free name. It is switched on.</summary>
    public LabRepeater AddNewRepeater(string namePattern)
    {
        var number = Enumerable.Range(1, int.MaxValue).First(number => _repeaters.All(repeater => repeater.Name != NameOf(namePattern, number)));
        return AddRepeater(
            NameOf(namePattern, number), FreePlace(RepeaterPlaces), RepeaterModel.Slr5500, RepeaterCodeplug.Sample, isOn: true);
    }

    /// <summary>Writes new settings into a repeater. It restarts.</summary>
    public void Program(LabRepeater repeater, RepeaterCodeplug codeplug)
    {
        var (model, isOn) = (repeater.Repeater.Model, repeater.Repeater.State != RepeaterState.Off);
        Disconnect(repeater);
        repeater.Repeater = new Repeater(model, codeplug.Configuration, clock);
        repeater.Codeplug = codeplug;
        repeater.Repeater.Changed += Update;
        repeater.Repeater.Switch(isOn);
        Update();
    }

    public void Remove(LabRepeater repeater)
    {
        _repeaters.Remove(repeater);
        Disconnect(repeater);
        Update();
    }

    /// <summary>Why the channel of a radio gets no repeater, from the repeater that comes closest, or null without repeaters.</summary>
    public RepeaterCheck? CheckRepeater(LabRadio radio) =>
        radio.Radio.ActiveChannel is { } channel ? FindRepeater(radio, channel, radio.Radio.PowerOf(channel)) : null;

    /// <summary>How far a station is heard, or null for a repeater or base station that doesn't work now.</summary>
    public Limits? ZoneOf(ILabStation station) => station switch
    {
        LabRadio { Radio: var radio } => Rules.LimitsOf(
            Link.RadioToRadio, radio.ActiveChannel is { } channel ? radio.PowerOf(channel) : PowerLevel.High),
        LabRepeater { Repeater: { IsReady: true } repeater } => Rules.LimitsOf(Link.RepeaterToRadio, repeater.Configuration.Power),
        LabBaseStation { Station.IsReady: true } => Rules.LimitsOf(Link.RepeaterToRadio, PowerLevel.High),
        _ => null,
    };

    /// <summary>
    /// The repeater or base station that carries the channel of a radio, also when the radio is too far away from it.
    /// Null when the channel is direct, or when no station fits it.
    /// </summary>
    public ILabStation? RelayOf(LabRadio radio) => radio.Radio.ActiveChannel switch
    {
        { Tetra.Mode: TetraMode.Tmo } => CheckBaseStation(radio) is { Miss: null or BaseStationMiss.OutOfRange } check ? check.Station : null,
        { } channel when radio.Radio.UsesRepeater(channel) =>
            CheckRepeater(radio) is { Miss: null or RepeaterMiss.OutOfRange } check ? check.Repeater : null,
        _ => null,
    };

    /// <summary>From how far a radio reaches its repeater or base station, in kilometres.</summary>
    public double ReachToRelay(LabRadio radio) => Rules.LimitsOf(
        Link.RadioToRepeater,
        radio.Radio.ActiveChannel is { Tetra: null } channel ? radio.Radio.PowerOf(channel) : PowerLevel.High).Bad;

    /// <summary>Adds a radio with a sample configuration, its own radio ID and a free name and place. It is switched on.</summary>
    public LabRadio AddNewRadio(string namePattern, RadioModel model)
    {
        var names = _radios.Select(radio => radio.Name).ToHashSet();
        var ids = _radios.Select(radio => radio.Radio.Configuration.General.RadioId).ToHashSet();
        var number = Enumerable.Range(1, int.MaxValue).First(
            number => !names.Contains(NameOf(namePattern, number)) && !ids.Contains(number));
        var radio = AddRadio(NameOf(namePattern, number), FreePlace(RadioPlaces), model, Codeplug.ForNewRadio(model, number));
        radio.Radio.SwitchOn(Radio.MaxVolume / 2);
        return radio;
    }

    private static void SetPower(Radio radio, bool isOn, int volume)
    {
        if (isOn)
        {
            radio.SwitchOn(volume);
        }
        else
        {
            radio.TurnVolumeKnob(volume);
        }
    }

    /// <summary>The first place without another station near it.</summary>
    private Position FreePlace(Position[] places)
    {
        var free = places.Where(place => Stations.All(station => station.Position.DistanceTo(place) >= 1)).ToList();
        return free.Count > 0 ? free[0] : places[0];
    }

    private static string NameOf(string pattern, int number) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, pattern, number);

    /// <summary>Writes new settings into a radio. It keeps its place and volume, and restarts.</summary>
    public void Program(LabRadio radio, Codeplug codeplug)
    {
        var (isOn, volume) = (radio.Radio.State != RadioState.Off, radio.Radio.Volume);
        Disconnect(radio);
        radio.Radio = new Radio(radio.Radio.Model, codeplug.Configuration, clock);
        radio.Codeplug = codeplug;
        radio.LastResult = null;
        Connect(radio);
        SetPower(radio.Radio, isOn, volume);
        Update();
    }

    public void Remove(LabRadio radio)
    {
        _radios.Remove(radio);
        Disconnect(radio);
        LastCall?.Forget(radio);
        if (LastCall?.Caller == radio)
        {
            LastCall = null;
        }
        Update();
    }

    public void Rename(ILabStation station, string name)
    {
        switch (station)
        {
            case LabRadio radio:
                radio.Name = name;
                break;
            case LabRepeater repeater:
                repeater.Name = name;
                break;
            case LabBaseStation baseStation:
                baseStation.Name = name;
                break;
        }
        Changed?.Invoke();
    }

    /// <summary>Moves a radio or another station. It can't leave the map.</summary>
    public void Move(ILabStation station, Position position)
    {
        position = new(Math.Clamp(position.X, 0, MapSize.X), Math.Clamp(position.Y, 0, MapSize.Y));
        switch (station)
        {
            case LabRadio radio:
                radio.Position = position;
                break;
            case LabRepeater repeater:
                repeater.Position = position;
                break;
            case LabBaseStation baseStation:
                baseStation.Position = position;
                break;
        }
        Update();
    }

    /// <summary>
    /// Says who would hear a call on a channel, if a radio had other settings. Each other radio counts with its best channel,
    /// as if it were on and did nothing else.
    /// </summary>
    /// <returns>Nothing when the channel can't start a call.</returns>
    public IReadOnlyList<ExpectedReception> Expect(LabRadio caller, Codeplug codeplug, int zoneIndex, int channelIndex)
    {
        using var radio = new Radio(caller.Radio.Model, codeplug.Configuration, clock);
        var channel = codeplug.Configuration.Zones[zoneIndex].Channels[channelIndex];
        var contact = radio.ContactOf(channel);
        if (channel.RxOnly || (channel.Analog is null && contact is null))
        {
            return [];
        }

        var signal = Signal.For(radio, channel, contact);
        if (channel.Tetra?.Mode == TetraMode.Tmo)
        {
            return ExpectInNetwork(caller, codeplug.Configuration, channel, signal);
        }
        var repeater = radio.UsesRepeater(channel) ? FindRepeater(caller, channel, signal.Power) : null;
        if (radio.UsesRepeater(channel) && repeater is not { Miss: null })
        {
            return [];
        }
        var sent = repeater is null ? FromRadio(new(caller, signal)) : FromRepeater(repeater.Repeater, new(caller, signal));
        return [.. _radios.Where(other => other != caller).Select(other => (
            from zone in other.Radio.Configuration.Zones
            from item in zone.Channels
            let uses = item.Digital is not null && item.RxFrequencyMhz != item.TxFrequencyMhz
            let reception = Receiver.Judge(sent.Signal, sent.QualityAt(other.Position), new Listener(other.Radio.Configuration, item, false, uses))
            select new ExpectedReception(other, zone, item, reception)).MaxBy(result => Rank(result.Reception))!)];
    }

    /// <summary>Whether a channel would find its repeater, if a radio had other settings. Null when it needs none or the lab has none.</summary>
    public RepeaterCheck? ExpectRepeater(LabRadio caller, Channel channel) =>
        channel.Digital is not null && channel.RxFrequencyMhz != channel.TxFrequencyMhz
            ? FindRepeater(caller, channel, channel.Power)
            : null;

    public void Dispose()
    {
        foreach (var radio in _radios)
        {
            Disconnect(radio);
        }
        _radios.Clear();
        foreach (var repeater in _repeaters)
        {
            Disconnect(repeater);
        }
        _repeaters.Clear();
        foreach (var station in _baseStations)
        {
            Disconnect(station);
        }
        _baseStations.Clear();
    }

    private void Connect(LabRadio radio)
    {
        radio.Radio.Changed += Update;
        radio.Radio.AskRepeater = (channel, contact) => channel.Tetra is null
            ? AskRepeater(radio, channel, contact) : AskNetwork(radio, channel, contact);
        radio.Radio.DeliverMessage = (channel, message) => Deliver(radio, channel, message);
        // A radio has to register before it can use TMO.
        radio.Radio.SetNetwork(false);
    }

    private void Disconnect(LabRepeater repeater)
    {
        repeater.Repeater.Changed -= Update;
        repeater.Repeater.Dispose();
        repeater.Calls.Clear();
    }

    private void Disconnect(LabRadio radio)
    {
        radio.Radio.Changed -= Update;
        radio.Radio.Dispose();
        radio.Call = null;
        radio.BaseStation = null;
        StopRegistration(radio);
        EndCall(radio);
    }

    /// <summary>A step can change a radio, and that raises this method again. Then the step is repeated until nothing changes.</summary>
    private void Update()
    {
        if (_isUpdating)
        {
            _mustRepeat = true;
            return;
        }

        _isUpdating = true;
        try
        {
            do
            {
                _mustRepeat = false;
                UpdateNetwork();
                UpdateCalls();
                UpdateRepeaters();
                UpdateBaseStations();
                IReadOnlyList<Broadcast> broadcasts =
                [
                    .. _calls.Values.Where(call => call.Signal.Tetra?.Mode != TetraMode.Tmo).Select(FromRadio),
                    .. _repeaters.SelectMany(repeater => repeater.Calls.Select(call => FromRepeater(repeater, call))),
                    .. _baseStations.SelectMany(station => station.Calls.Select(call => FromBaseStation(station, call))),
                ];
                foreach (var call in _calls.Values)
                {
                    call.Relays = RelaysOf(call);
                }
                foreach (var radio in _radios)
                {
                    UpdateReceiver(radio, broadcasts);
                }
                UpdateAlarms();
            }
            while (_mustRepeat);
        }
        finally
        {
            _isUpdating = false;
        }
        CompareScene();
        Changed?.Invoke();
    }

    /// <summary>The result of a finished call stays true until something that decided it changes.</summary>
    private void CompareScene()
    {
        IReadOnlyList<object?> scene =
        [
            .. _radios.Select(radio => (
                radio.Radio, radio.Position, radio.Radio.IsReady, radio.Radio.Channel, radio.Radio.TransmitBlock,
                Signal: radio.Radio.Channel is { } channel ? (radio.Radio.PowerOf(channel), radio.Radio.TransmitFrequencyOf(channel)) : default)),
            .. _repeaters.Select(repeater => (repeater.Repeater, repeater.Position, repeater.Repeater.IsReady)),
            .. _baseStations.Select(station => (station.Station, station.Position, station.Station.IsReady)),
        ];
        if (_calls.Count == 0 && LastCall is { } call && !scene.SequenceEqual(_scene))
        {
            call.IsCurrent = false;
        }
        _scene = scene;
    }

    private IReadOnlyList<CallRelay> RelaysOf(LabCall call) =>
    [
        .. _repeaters.Where(repeater => repeater.Calls.Contains(call)).Select(repeater =>
            new CallRelay(call.Caller, repeater, QualityAtRepeater(call.Caller, call.Signal.Power, repeater))),
        .. _baseStations.Where(station => station.Calls.Contains(call)).Select(station =>
            station == call.Caller.BaseStation || call.Caller.BaseStation is not { } home
                ? new CallRelay(call.Caller, station, QualityBetween(call.Caller, station))
                : new CallRelay(home, station, null)),
    ];

    private void UpdateCalls()
    {
        foreach (var radio in _radios)
        {
            var signal = Signal.Of(radio.Radio);
            if (signal == _calls.GetValueOrDefault(radio)?.Signal)
            {
                continue;
            }
            EndCall(radio);
            if (signal is not null)
            {
                LastCall = _calls[radio] = new(radio, signal);
            }
        }
    }

    private void EndCall(LabRadio radio)
    {
        if (_calls.Remove(radio, out var call))
        {
            call.IsActive = false;
        }
        if (_alarms.Remove(radio, out var timer))
        {
            timer.Dispose();
        }
    }

    private Broadcast FromRadio(LabCall call) => new(
        call, call.Signal, receiver => Rules.Rate(Link.RadioToRadio, call.Signal.Power, call.Caller.Position.DistanceTo(receiver)), call.Caller);

    private Broadcast FromRepeater(LabRepeater repeater, LabCall call)
    {
        var configuration = repeater.Repeater.Configuration;
        var quality = QualityAtRepeater(call.Caller, call.Signal.Power, repeater);
        return new Broadcast(
            call,
            call.Signal with { FrequencyMhz = configuration.TxFrequencyMhz, Power = configuration.Power },
            receiver => Worse(quality, QualityFrom(repeater, receiver)),
            repeater);
    }

    private Quality? QualityAtRepeater(LabRadio radio, PowerLevel power, LabRepeater repeater) =>
        Rules.Rate(Link.RadioToRepeater, power, radio.Position.DistanceTo(repeater.Position));

    private Quality? QualityFrom(LabRepeater repeater, Position receiver) =>
        Rules.Rate(Link.RepeaterToRadio, repeater.Repeater.Configuration.Power, repeater.Position.DistanceTo(receiver));

    private static Quality? Worse(Quality? one, Quality? two) => one is null || two is null ? null : one < two ? one : two;

    /// <summary>Gives each slot its call, and wakes the repeaters that radios are waiting for.</summary>
    private void UpdateRepeaters()
    {
        foreach (var repeater in _repeaters)
        {
            foreach (var call in repeater.Calls.Where(call => !call.IsActive || !Hears(repeater, call)).ToList())
            {
                repeater.Calls.Remove(call);
                // A repeater that has been switched off has already dropped its calls.
                if (repeater.Repeater.IsReady)
                {
                    repeater.Repeater.EndCall(call.Signal);
                }
            }
            foreach (var call in _calls.Values.Where(call =>
                call.Signal.Digital?.TimeSlot is not null && !repeater.Calls.Contains(call)
                && Hears(repeater, call) && repeater.Repeater.Admits(call.Signal)))
            {
                repeater.Calls.Add(call);
                repeater.Repeater.StartCall(call.Signal);
            }
        }

        foreach (var radio in _radios.Where(radio => radio.Radio.State == RadioState.WakingRepeater))
        {
            if (FindRepeater(radio, radio.Radio.Transmission!.Channel, radio.Radio.Transmission.Power) is { Miss: null } found)
            {
                found.Repeater.Repeater.Wake();
            }
        }
    }

    /// <summary>A repeater sends on a call with its receive frequency and color code. The radio's own receive frequency doesn't matter.</summary>
    private bool Hears(LabRepeater repeater, LabCall call) =>
        repeater.Repeater.IsReady
        && call.Signal.FrequencyMhz == repeater.Repeater.Configuration.RxFrequencyMhz
        && call.Signal.Digital!.ColorCode == repeater.Repeater.Configuration.ColorCode
        && QualityAtRepeater(call.Caller, call.Signal.Power, repeater) is not null;

    /// <summary>The first repeater that a radio can use, or the one that comes closest to it.</summary>
    private RepeaterCheck? FindRepeater(LabRadio radio, Channel channel, PowerLevel power) =>
        _repeaters.Select(repeater => Check(radio, channel, power, repeater)).MaxBy(check => check.Miss is { } miss ? (int)miss : int.MaxValue);

    /// <summary>
    /// The radio must reach the repeater, and it must hear the answer. So the two frequencies are crossed (CPS 2.46.1.22),
    /// and the color code is the same (2.46.1.8).
    /// </summary>
    private RepeaterCheck Check(LabRadio radio, Channel channel, PowerLevel power, LabRepeater repeater)
    {
        var configuration = repeater.Repeater.Configuration;
        if (!repeater.Repeater.IsReady)
        {
            return new(repeater, RepeaterMiss.Off);
        }
        if (channel.TxFrequencyMhz != configuration.RxFrequencyMhz)
        {
            return new(repeater, RepeaterMiss.DifferentUplink, null, channel.TxFrequencyMhz, configuration.RxFrequencyMhz);
        }
        if (channel.RxFrequencyMhz != configuration.TxFrequencyMhz)
        {
            return new(repeater, RepeaterMiss.DifferentDownlink, null, channel.RxFrequencyMhz, configuration.TxFrequencyMhz);
        }
        if (QualityAtRepeater(radio, power, repeater) is not { } quality || QualityFrom(repeater, radio.Position) is null)
        {
            return new(repeater, RepeaterMiss.OutOfRange);
        }
        return channel.Digital?.ColorCode == configuration.ColorCode
            ? new(repeater, null, quality)
            : new(repeater, RepeaterMiss.DifferentColorCode, null, channel.Digital?.ColorCode, configuration.ColorCode);
    }

    /// <summary>
    /// Carries a message on the way that a call would take. It takes no time, and a repeater doesn't have to wake up first.
    /// Nobody confirms a message for a group, so only its way to the repeater or network matters.
    /// </summary>
    private bool Deliver(LabRadio sender, Channel channel, RadioMessage message)
    {
        var call = new LabCall(sender, Signal.For(sender.Radio, channel, message.Contact));
        IReadOnlyList<Broadcast> broadcasts = channel switch
        {
            { Tetra.Mode: TetraMode.Tmo } => sender.BaseStation is not { } home ? []
                : [.. _baseStations.Where(station => station.Station.IsReady && IsSameNetwork(station, home)).Select(station => FromBaseStation(station, call))],
            _ when sender.Radio.UsesRepeater(channel) =>
                FindRepeater(sender, channel, call.Signal.Power) is { Miss: null } check ? [FromRepeater(check.Repeater, call)] : [],
            _ => [FromRadio(call)],
        };
        var receivers = _radios
            .Where(radio => radio != sender && broadcasts.Any(broadcast => Receive(radio, broadcast).Reception.IsHeard))
            .Where(radio => radio.Radio.ReceiveMessage(
                sender.Radio.Configuration.General.RadioId,
                message.Contact.CallType == CallType.Group ? message.Contact.CallId : null,
                message.Text,
                message.Status))
            .ToList();
        return broadcasts.Count > 0 && (message.Contact.CallType == CallType.Group || receivers.Count > 0);
    }

    private RepeaterAnswer AskRepeater(LabRadio radio, Channel channel, Contact contact)
    {
        var signal = Signal.For(radio.Radio, channel, contact);
        return FindRepeater(radio, channel, signal.Power) switch
        {
            { Miss: null, Repeater.Repeater: var repeater } => !repeater.Admits(signal) ? RepeaterAnswer.SlotBusy
                : repeater.State == RepeaterState.Asleep ? RepeaterAnswer.Asleep
                : RepeaterAnswer.Ready,
            _ => RepeaterAnswer.None,
        };
    }

    private void UpdateReceiver(LabRadio radio, IReadOnlyList<Broadcast> broadcasts)
    {
        if (radio.Radio.State != RadioState.Receiving)
        {
            radio.Call = null;
        }

        // One call can arrive twice, for example from a radio and from its repeater. The better result counts.
        var results = broadcasts
            .Where(broadcast => broadcast.Call.Caller != radio)
            .Select(broadcast => Receive(radio, broadcast))
            .GroupBy(arrival => arrival.Broadcast.Call)
            .Select(arrivals => arrivals.MaxBy(arrival => Rank(arrival.Reception))!)
            .ToList();
        // A radio stays with the call that it already plays.
        var played = results.Where(result => result.Reception.IsHeard)
            .MaxBy(result => result.Broadcast.Call == radio.Call ? 1 : 0);

        foreach (var result in results)
        {
            result.Broadcast.Call.Record(
                radio, result.Reception.IsHeard && result != played ? new(MissReason.InAnotherCall) : result.Reception,
                result.Broadcast.Source);
        }
        // In TMO, the other calls of the network have their own slots.
        SetActivity(radio.Radio, played is null ? [.. results.Where(result => result.Broadcast.Station is null)] : []);
        Play(radio, played);
    }

    private static Arrival Receive(LabRadio radio, Broadcast broadcast)
    {
        var (reception, channel) = Receiver.Judge(broadcast.Signal, broadcast.QualityAt(radio.Position), radio.Radio);
        return new(broadcast, (CheckRegistration(radio, broadcast, reception), channel));
    }

    private static void Play(LabRadio radio, Arrival? played)
    {
        if (played is not null && radio.Call != played.Broadcast.Call)
        {
            radio.Call = played.Broadcast.Call;
            radio.Radio.StartReceiving(CallOf(played, radio.Radio));
        }
        else if (played is null && radio.Call is not null)
        {
            radio.Call = null;
            radio.Radio.StopReceiving();
        }
    }

    private static IncomingCall CallOf(Arrival arrival, Radio radio)
    {
        var channel = ReferenceEquals(arrival.Channel, radio.Channel) ? null : arrival.Channel;
        return arrival.Broadcast.Signal is { Target: { } target } signal
            ? new(
                target.CallType,
                target.CallerId,
                IsEncrypted: signal.Digital?.Privacy is not null,
                IsEmergency: signal.IsEmergency,
                GroupId: target.CallType == CallType.Group ? target.CalledId : null,
                Channel: channel)
            : new(null, null, Channel: channel);
    }

    /// <summary>A signal that a radio doesn't play still makes its channel busy (CPS 2.46.3.39).</summary>
    private static void SetActivity(Radio radio, IReadOnlyList<Arrival> arrivals)
    {
        var misses = arrivals.Select(arrival => arrival.Reception.Miss).ToHashSet();
        var activity =
            misses.Overlaps([MissReason.AnotherGroup, MissReason.AnotherRadio, MissReason.UnknownPrivacyKey]) ? ChannelActivity.SameColorCode
            : misses.Overlaps([MissReason.DifferentMode, MissReason.DifferentBandwidth, MissReason.DifferentColorCode, MissReason.DifferentTone])
                ? ChannelActivity.Other
            : ChannelActivity.None;
        if (activity != radio.ChannelActivity)
        {
            radio.SetChannelActivity(activity);
        }
    }

    /// <summary>
    /// A radio that receives an alarm confirms it by itself (CPS 2.46.3.14 and 2.28.1.7). The simulator allows it to every
    /// radio, although the help recommends only one.
    /// </summary>
    private void UpdateAlarms()
    {
        foreach (var call in _calls.Values.Where(call => call.Signal.IsEmergency && !_alarms.ContainsKey(call.Caller)))
        {
            if (call.Receptions.Values.Any(reception => reception.IsHeard))
            {
                _alarms[call.Caller] = clock.CreateTimer(
                    _ => call.Caller.Radio.AcknowledgeEmergency(), null, AlarmTime, Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <summary>Orders results from a clear miss to the best voice.</summary>
    private static int Rank(Reception reception) => reception.Miss is { } miss ? (int)miss : 100 + (int)reception.Quality!.Value;

    /// <summary>A signal at the place where it leaves an antenna.</summary>
    /// <param name="Source">The radio, repeater or base station that sends it.</param>
    private sealed record Broadcast(LabCall Call, Signal Signal, Func<Position, Quality?> QualityAt, ILabStation Source)
    {
        /// <summary>The TETRA base station that sends it, or null.</summary>
        public LabBaseStation? Station => Source as LabBaseStation;
    }

    private sealed record Arrival(Broadcast Broadcast, (Reception Reception, Channel? Channel) Result)
    {
        public Reception Reception => Result.Reception;

        public Channel? Channel => Result.Channel;
    }
}

/// <param name="Channel">The channel of the other radio that comes closest to hearing the call.</param>
public sealed record ExpectedReception(LabRadio Radio, Zone Zone, Channel Channel, Reception Reception);
