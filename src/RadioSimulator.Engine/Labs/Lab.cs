using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

using Range = RadioSimulator.Engine.Air.Range;

namespace RadioSimulator.Engine.Labs;

/// <summary>Several radios that share the air. After every change it decides again who hears whom.</summary>
public sealed partial class Lab(TimeProvider clock) : IDisposable
{
    /// <summary>How long an alarm sounds before the first radio that hears it confirms it. The time is ours.</summary>
    public static readonly TimeSpan AlarmTime = TimeSpan.FromSeconds(3);

    /// <summary>More radios don't fit on the screen of a student.</summary>
    public const int MaxRadios = 8;

    public const int MaxRepeaters = 2;

    /// <summary>
    /// The first corner of the map, in kilometres. The map is so large because the range of a repeater is 50 km. The place
    /// (10, 6) is its middle.
    /// </summary>
    public static readonly Position MapStart = new(-50, -30);

    /// <summary>The opposite corner.</summary>
    public static readonly Position MapEnd = new(70, 42);

    // Far enough apart that their labels on the map can be read. The first three radios hear each other well.
    private static readonly Position[] RadioPlaces =
        [new(10, 6), new(8.6, 4.5), new(11.4, 4.5), new(8.6, 7.5), new(11.4, 7.5), new(7.2, 6), new(12.8, 6), new(7.2, 9)];
    private static readonly Position[] RepeaterPlaces = [new(10, 3), new(12.8, 3)];

    private readonly List<LabRadio> _radios = [];
    private readonly List<LabRepeater> _repeaters = [];

    /// <summary>The transmissions of this moment, by their caller.</summary>
    private readonly Dictionary<LabRadio, LabCall> _calls = [];

    private readonly Dictionary<LabRadio, ITimer> _alarms = [];

    // How the lab was after the last update, to see what has changed.
    private IReadOnlyList<object?> _scene = [];
    private IReadOnlyDictionary<LabRadio, Sender> _senders = new Dictionary<LabRadio, Sender>();
    private int _lastId;
    private bool _isUpdating;
    private bool _mustRepeat;

    /// <summary>Something that the user can see may have changed.</summary>
    public event Action? Changed;

    /// <summary>The task that the user works on, with its results, or null.</summary>
    public Exercise? Exercise { get; private set; }

    public IReadOnlyList<LabRadio> Radios => _radios;

    public IReadOnlyList<LabRepeater> Repeaters => _repeaters;

    /// <summary>The radios and the repeaters.</summary>
    public IEnumerable<ILabStation> Stations => [.. _radios, .. _repeaters];

    /// <summary>The newest transmission, which can already be over, or null.</summary>
    public LabCall? LastCall { get; private set; }

    /// <summary>The calls to show on the map: those of this moment, or else the last one while its caller would send it again.</summary>
    public IReadOnlyList<LabCall> ShownCalls =>
        _calls.Count > 0 ? [.. _calls.Values] : LastCall is { IsCurrent: true } last ? [last] : [];

    /// <summary>
    /// What a radio does with the calls to show, or null. Two calls can be on the air, and then the one that it plays counts.
    /// </summary>
    public (LabCall Call, CallArrival Arrival)? ResultOf(LabRadio radio) => ShownCalls
        .Where(call => call.Arrivals.ContainsKey(radio))
        .Select(call => ((LabCall Call, CallArrival Arrival)?)(call, call.Arrivals[radio]))
        .MaxBy(result => result!.Value.Arrival.Reception.IsHeard);

    public LabRadio AddRadio(Position position, RadioModel model, Codeplug codeplug) =>
        AddRadio(new SavedRadio(model, position, IsOn: false, Volume: 0, ZoneIndex: 0, ChannelPosition: 1, codeplug, IsOnMap: true));

    private LabRadio AddRadio(SavedRadio saved)
    {
        var radio = new LabRadio(this, ++_lastId, saved.Position, CreateRadio(saved), saved.Codeplug) { Key = saved.Key, Stored = saved };
        _devices.Add(radio);
        Show(radio, saved.IsOnMap);
        return radio;
    }

    /// <summary>Replaces everything in the lab with a saved one.</summary>
    public void Open(LabFile file)
    {
        Exercise = null;
        foreach (var station in _devices.ToList())
        {
            Remove(station);
        }
        foreach (var saved in file.Radios)
        {
            AddRadio(saved);
        }
        foreach (var saved in file.Repeaters)
        {
            AddRepeater(saved.Name, saved.Position, saved.Model, saved.Codeplug, saved.IsOn, saved.IsOnMap, saved.Key);
        }
        Exercise = file.Exercise;
        RaiseChanged();
    }

    /// <summary>The student ticks a step of the exercise, or takes the tick back.</summary>
    /// <param name="number">Starts at 1.</param>
    public void ToggleStep(int number)
    {
        Exercise?.ToggleStep(number);
        RaiseChanged();
    }

    /// <summary>Leaves the exercise. The devices stay as they are.</summary>
    public void EndExercise()
    {
        Exercise = null;
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        Exercise?.Update(this, _calls.Values, clock.GetUtcNow());
        Changed?.Invoke();
    }

    public LabRepeater AddRepeater(string name, Position position, RepeaterModel model, RepeaterCodeplug codeplug, bool isOn, bool isOnMap = true, string? key = null)
    {
        var repeater = new LabRepeater(++_lastId, name, position, new Repeater(model, codeplug.Configuration, clock), codeplug)
        {
            Key = key,
            IsOnMap = false,
            WasOn = isOn,
        };
        _devices.Add(repeater);
        Show(repeater, isOnMap);
        return repeater;
    }

    /// <summary>Adds a repeater with a free name. It is switched on, and on the map when there is room.</summary>
    /// <param name="codeplug">Null for the sample configuration.</param>
    public LabRepeater AddNewRepeater(string namePattern, RepeaterCodeplug? codeplug = null) => AddRepeater(
        FreeName(namePattern), FreePlace(RepeaterPlaces), RepeaterModel.Slr5500, codeplug ?? RepeaterCodeplug.Sample,
        isOn: true, isOnMap: _repeaters.Count < MaxRepeaters);

    /// <summary>Writes new settings into a repeater. It restarts.</summary>
    public void Program(LabRepeater repeater, RepeaterCodeplug codeplug)
    {
        var (model, isOn) = (repeater.Repeater.Model, repeater.Repeater.State != RepeaterState.Off);
        Disconnect(repeater);
        repeater.Repeater = new Repeater(model, codeplug.Configuration, clock);
        repeater.Codeplug = codeplug;
        if (!repeater.IsOnMap)
        {
            RaiseChanged();
            return;
        }
        repeater.Repeater.Changed += Update;
        repeater.Repeater.Switch(isOn);
        Update();
    }

    /// <summary>Why the channel of a radio gets no repeater, from the repeater that comes closest, or null without repeaters.</summary>
    public RepeaterCheck? CheckRepeater(LabRadio radio) =>
        radio.Radio.ActiveChannel is { } channel
            ? FindRepeater(radio, radio.Radio.Configuration, channel, radio.Radio.WattsOf(channel)) : null;

    /// <summary>How far a station is heard in kilometres, or null for a repeater that doesn't work now.</summary>
    public static double? RangeOf(ILabStation station) => station switch
    {
        LabRadio { Radio: var radio } => Range.KilometresOf(radio.ActiveChannel is { } channel
            ? radio.WattsOf(channel) : Range.WattsOf(radio.Model.Bands, 0, PowerLevel.High)),
        LabRepeater { Repeater: { IsReady: true } repeater } => Range.KilometresOf(repeater.Watts),
        _ => null,
    };

    /// <summary>
    /// The repeater that carries the channel of a radio, also when the radio is too far away from it.
    /// Null when the channel is direct, or when no repeater fits it.
    /// </summary>
    public ILabStation? RelayOf(LabRadio radio) => radio.Radio.ActiveChannel switch
    {
        { } channel when radio.Radio.UsesRepeater(channel) =>
            CheckRepeater(radio) is { Miss: null or RepeaterMiss.OutOfRange } check ? check.Repeater : null,
        _ => null,
    };

    /// <summary>Adds a radio with a free place. It is switched on, and on the map when there is room.</summary>
    /// <param name="codeplug">Null for a sample configuration with a free radio ID and alias.</param>
    public LabRadio AddNewRadio(RadioModel model, Codeplug? codeplug = null) => AddRadio(new SavedRadio(
        model, FreePlace(RadioPlaces), IsOn: true, Volume: Radio.MaxVolume / 2, ZoneIndex: 0, ChannelPosition: 1,
        codeplug ?? NewRadioCodeplug(model), IsOnMap: _radios.Count < MaxRadios));

    /// <summary>A sample configuration with a radio ID and an alias that no other radio has.</summary>
    public Codeplug NewRadioCodeplug(RadioModel model)
    {
        var radios = _devices.OfType<LabRadio>().ToList();
        return Codeplug.ForNewRadio(model, Enumerable.Range(1, int.MaxValue).First(
            number => radios.All(radio => radio.RadioId != number && radio.Alias != Codeplug.AliasOf(number))));
    }

    /// <summary>The ID tells radios with the same alias apart. After loading one file twice, only a number can.</summary>
    internal string NameOf(LabRadio radio)
    {
        var same = _devices.OfType<LabRadio>().Where(other => other.Alias == radio.Alias).ToList();
        if (same.Count < 2)
        {
            return radio.Alias;
        }
        var equal = same.Where(other => other.RadioId == radio.RadioId).ToList();
        return $"{radio.Alias} (ID {radio.RadioId}{(equal.Count < 2 ? "" : $", {equal.IndexOf(radio) + 1}")})";
    }

    private string FreeName(string namePattern) => Enumerable.Range(1, int.MaxValue)
        .Select(number => NameOf(namePattern, number)).First(name => _devices.All(device => device.Name != name));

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
        // A device that isn't on the map can come back, so its place counts too while there are others.
        return places.Where(place => IsFree(_devices, place)).Concat(places.Where(place => IsFree(Stations, place))).FirstOrDefault(places[0]);

        static bool IsFree(IEnumerable<ILabStation> stations, Position place) =>
            stations.All(station => station.Position.DistanceTo(place) >= 1);
    }

    private static string NameOf(string pattern, int number) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, pattern, number);

    /// <summary>Writes new settings into a radio. It keeps its place and volume, and restarts.</summary>
    public void Program(LabRadio radio, Codeplug codeplug)
    {
        if (radio.Stored is { } stored)
        {
            radio.Stored = stored with { Codeplug = codeplug, ZoneIndex = 0, ChannelPosition = 1 };
            radio.Radio.Dispose();
            radio.Radio = CreateRadio(radio.Stored);
            radio.Codeplug = codeplug;
            RaiseChanged();
            return;
        }
        var (isOn, volume) = (radio.Radio.State != RadioState.Off, radio.Radio.Volume);
        Disconnect(radio);
        radio.Radio = new Radio(radio.Radio.Model, codeplug.Configuration, clock);
        radio.Codeplug = codeplug;
        radio.LastResult = null;
        Connect(radio);
        SetPower(radio.Radio, isOn, volume);
        Update();
    }

    /// <summary>Moves a radio or a repeater. It can't leave the map.</summary>
    public void Move(ILabStation station, Position position)
    {
        position = new(Math.Clamp(position.X, MapStart.X, MapEnd.X), Math.Clamp(position.Y, MapStart.Y, MapEnd.Y));
        switch (station)
        {
            case LabRadio radio:
                radio.Position = position;
                break;
            case LabRepeater repeater:
                repeater.Position = position;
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
        var repeater = radio.UsesRepeater(channel) ? FindRepeater(caller, codeplug.Configuration, channel, signal.Watts) : null;
        if (radio.UsesRepeater(channel) && repeater is not { Miss: null })
        {
            return [];
        }
        var sent = repeater is null ? FromRadio(new(caller, signal)) : FromRepeater(repeater.Repeater, new(caller, signal));
        return [.. _radios.Where(other => other != caller).Select(other => (
            from zone in other.Radio.Configuration.Zones
            from item in zone.Channels
            let uses = item.Digital is not null && item.RxFrequencyMhz != item.TxFrequencyMhz
            let reception = Receiver.Judge(sent.Signal, sent.Reaches(other.Position), new Listener(other.Radio.Configuration, item, false, uses))
            select new ExpectedReception(other, zone, item, reception)).MaxBy(result => Rank(result.Reception))!)];
    }

    /// <summary>Whether a channel would find its repeater, if a radio had other settings. Null when it needs none or the lab has none.</summary>
    public RepeaterCheck? ExpectRepeater(LabRadio caller, RadioConfiguration configuration, Channel channel) =>
        channel.Digital is not null && channel.RxFrequencyMhz != channel.TxFrequencyMhz
            ? FindRepeater(caller, configuration, channel, Range.WattsOf(caller.Radio.Model.Bands, channel.TxFrequencyMhz, channel.Power))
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
        _devices.Clear();
    }

    private void Connect(LabRadio radio)
    {
        radio.Radio.Changed += Update;
        radio.Radio.AskRepeater = (channel, contact) => AskRepeater(radio, channel, contact);
        radio.Radio.DeliverMessage = (channel, message) => Deliver(radio, channel, message);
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
                UpdateCalls();
                UpdateRepeaters();
                IReadOnlyList<Broadcast> broadcasts =
                [
                    .. _calls.Values.Where(call => !call.NeedsRelay || (!_repeaters.Any(repeater => repeater.Calls.Contains(call)))).Select(FromRadio),
                    .. _repeaters.SelectMany(repeater => repeater.Calls.Select(call => FromRepeater(repeater, call))),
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
        RaiseChanged();
    }

    /// <summary>
    /// After a call, a change of the lab can change who would receive it. So the result is recalculated, unless the caller
    /// would now send something else, or a radio has tried another call since then.
    /// </summary>
    private void CompareScene()
    {
        var senders = _radios.ToDictionary(radio => radio, SenderOf);
        IReadOnlyList<object?> scene =
        [
            .. _radios.Select(radio => (radio.Radio, radio.Position, radio.Radio.IsReady, radio.Radio.Channel)),
            .. _repeaters.Select(repeater => (repeater.Repeater, repeater.Position, repeater.Repeater.IsReady)),
        ];
        if (_calls.Count == 0 && LastCall is { IsCurrent: true } call)
        {
            if (senders[call.Caller] != _senders.GetValueOrDefault(call.Caller) || _radios.Any(IsRefusedNow))
            {
                call.IsCurrent = false;
            }
            else if (!scene.SequenceEqual(_scene))
            {
                Recalculate(call);
            }
        }
        (_scene, _senders) = (scene, senders);

        bool IsRefusedNow(LabRadio radio) =>
            radio.Radio.TransmitBlock is { } block && _senders.GetValueOrDefault(radio)?.Block != block;
    }

    /// <summary>Everything about a radio that decides what it sends, except its place.</summary>
    private static Sender SenderOf(LabRadio radio) => new(
        radio.Radio, radio.Radio.IsReady, radio.Radio.Channel, radio.Radio.TransmitBlock,
        radio.Radio.Channel is { } channel ? (radio.Radio.PowerOf(channel), radio.Radio.TransmitFrequencyOf(channel)) : default);

    /// <summary>Decides who would receive a finished call, if its caller sent it again from its place of this moment.</summary>
    private void Recalculate(LabCall call)
    {
        var repeaters = call.NeedsRelay ? _repeaters.Where(repeater => Hears(repeater, call)).ToList() : [];
        IReadOnlyList<Broadcast> broadcasts =
            repeaters.Count == 0 ? [FromRadio(call)] : [.. repeaters.Select(repeater => FromRepeater(repeater, call))];
        call.Recalculate(
            [.. repeaters.Select(repeater => new CallRelay(call.Caller, repeater))],
            _radios.Where(radio => radio != call.Caller).Select(radio =>
            {
                var best = broadcasts.Select(broadcast => Receive(radio, broadcast)).MaxBy(arrival => Rank(arrival.Reception))!;
                return (radio, new CallArrival(best.Reception, best.Broadcast.Source, best.Broadcast.Reaches(radio.Position)));
            }));
    }

    private IReadOnlyList<CallRelay> RelaysOf(LabCall call) =>
    [
        .. _repeaters.Where(repeater => repeater.Calls.Contains(call)).Select(repeater =>
            new CallRelay(call.Caller, repeater)),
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

    private static Broadcast FromRadio(LabCall call) => new(call, call.Signal, call.Caller);

    private static Broadcast FromRepeater(LabRepeater repeater, LabCall call) => new(
        call,
        call.Signal with
        {
            FrequencyMhz = repeater.Repeater.Configuration.TxFrequencyMhz,
            Power = repeater.Repeater.Configuration.Power,
            Watts = repeater.Repeater.Watts,
        },
        repeater);

    private static bool Reaches(ILabStation sender, decimal watts, Position receiver) =>
        sender.Position.DistanceTo(receiver) <= Range.KilometresOf(watts);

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
            if (FindRepeater(radio, radio.Radio.Configuration, radio.Radio.Transmission!.Channel, radio.Radio.WattsOf(radio.Radio.Transmission.Channel)) is { Miss: null } found)
            {
                found.Repeater.Repeater.Wake();
            }
        }
    }

    /// <summary>A repeater sends on a call with its receive frequency and color code, if the radio has access. The radio's own receive frequency doesn't matter.</summary>
    private bool Hears(LabRepeater repeater, LabCall call) =>
        repeater.Repeater.IsReady
        && call.Signal.FrequencyMhz == repeater.Repeater.Configuration.RxFrequencyMhz
        && call.Signal.Digital!.ColorCode == repeater.Repeater.Configuration.ColorCode
        && repeater.Repeater.Configuration.Access.Check(call.Signal.Digital.RasKey, call.Signal.Target!.CallerId) is null
        && Reaches(call.Caller, call.Signal.Watts, repeater.Position);

    /// <summary>The first repeater that a radio can use, or the one that comes closest to it.</summary>
    private RepeaterCheck? FindRepeater(LabRadio radio, RadioConfiguration configuration, Channel channel, decimal watts) =>
        _repeaters.Select(repeater => Check(radio, configuration, channel, watts, repeater)).MaxBy(check => check.Miss is { } miss ? (int)miss : int.MaxValue);

    /// <summary>
    /// The radio must reach the repeater, and it must hear the answer. So the two frequencies are crossed (CPS 2.46.1.22),
    /// and the color code is the same (2.46.1.8). A repeater can also ask for a RAS key and check the radio ID (2.10.5).
    /// </summary>
    private RepeaterCheck Check(LabRadio radio, RadioConfiguration own, Channel channel, decimal watts, LabRepeater repeater)
    {
        var configuration = repeater.Repeater.Configuration;
        if (!repeater.Repeater.IsReady)
        {
            return new(repeater, RepeaterMiss.Off);
        }
        if (channel.TxFrequencyMhz != configuration.RxFrequencyMhz)
        {
            return new(repeater, RepeaterMiss.DifferentUplink, channel.TxFrequencyMhz, configuration.RxFrequencyMhz);
        }
        if (channel.RxFrequencyMhz != configuration.TxFrequencyMhz)
        {
            return new(repeater, RepeaterMiss.DifferentDownlink, channel.RxFrequencyMhz, configuration.TxFrequencyMhz);
        }
        if (!Reaches(radio, watts, repeater.Position) || !Reaches(repeater, repeater.Repeater.Watts, radio.Position))
        {
            return new(repeater, RepeaterMiss.OutOfRange);
        }
        if (channel.Digital is not { } digital || digital.ColorCode != configuration.ColorCode)
        {
            return new(repeater, RepeaterMiss.DifferentColorCode, channel.Digital?.ColorCode, configuration.ColorCode);
        }
        return configuration.Access.Check(own.RasKeyOf(digital), own.General.RadioId) is { } access
            ? new(repeater, RepeaterMiss.AccessRefused, own.General.RadioId, Access: access)
            : new(repeater, null);
    }

    /// <summary>
    /// Carries a message on the way that a call would take. It takes no time, and a repeater doesn't have to wake up first.
    /// Nobody confirms a message for a group, so only its way to the repeater matters.
    /// </summary>
    private bool Deliver(LabRadio sender, Channel channel, RadioMessage message)
    {
        var call = new LabCall(sender, Signal.For(sender.Radio, channel, message.Contact));
        IReadOnlyList<Broadcast> broadcasts = channel switch
        {
            _ when sender.Radio.UsesRepeater(channel) =>
                FindRepeater(sender, sender.Radio.Configuration, channel, call.Signal.Watts) is { Miss: null } check ? [FromRepeater(check.Repeater, call)] : [],
            _ => [FromRadio(call)],
        };
        var receivers = _radios
            .Where(radio => radio != sender && broadcasts.Any(broadcast => Receive(radio, broadcast).Reception.IsHeard))
            .Where(radio => radio.Radio.ReceiveMessage(
                sender.Radio.Configuration.General.RadioId,
                message.Contact.CallType == CallType.Group ? message.Contact.CallId : null,
                message.Text))
            .ToList();
        return broadcasts.Count > 0 && (message.Contact.CallType == CallType.Group || receivers.Count > 0);
    }

    private RepeaterAnswer AskRepeater(LabRadio radio, Channel channel, Contact contact)
    {
        var signal = Signal.For(radio.Radio, channel, contact);
        return FindRepeater(radio, radio.Radio.Configuration, channel, signal.Watts) switch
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

        radio.Radio.SetSignal(broadcasts
            .Where(broadcast => broadcast.Call.Caller != radio && radio.Radio.IsReady
                && broadcast.Signal.FrequencyMhz == radio.Radio.ActiveChannel?.RxFrequencyMhz && broadcast.Reaches(radio.Position))
            .Max(broadcast => (int?)Range.DbmAt(broadcast.Source.Position.DistanceTo(radio.Position), broadcast.Signal.Watts)));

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
                radio,
                new(result.Reception.IsHeard && result != played ? new(MissReason.InAnotherCall) : result.Reception,
                    result.Broadcast.Source, result.Broadcast.Reaches(radio.Position)));
        }
        SetActivity(radio.Radio, played is null ? results : []);
        Play(radio, played);
    }

    private static Arrival Receive(LabRadio radio, Broadcast broadcast)
    {
        // The other radios listen to the repeater of their channel. Nobody plays what a caller sends to it.
        if (broadcast is { Call.NeedsRelay: true, Source: LabRadio })
        {
            return new(broadcast, (new(MissReason.NotRelayed), null));
        }
        return new(broadcast, Receiver.Judge(broadcast.Signal, broadcast.Reaches(radio.Position), radio.Radio));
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
            misses.Overlaps([MissReason.AnotherGroup, MissReason.AnotherRadio, MissReason.UnknownPrivacyKey, MissReason.ClearVoiceIgnored]) ? ChannelActivity.SameColorCode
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
    private static int Rank(Reception reception) => reception.Miss is { } miss ? (int)miss : reception.IsScrambled ? 99 : 100;

    /// <param name="Block">Why the radio has refused to send, or null.</param>
    private sealed record Sender(
        Radio Radio, bool IsReady, Channel? Channel, TransmitBlock? Block, (PowerLevel Power, decimal FrequencyMhz) Signal);

    /// <summary>A signal at the place where it leaves an antenna.</summary>
    /// <param name="Source">The radio or repeater that sends it.</param>
    private sealed record Broadcast(LabCall Call, Signal Signal, ILabStation Source)
    {
        public bool Reaches(Position receiver) => Lab.Reaches(Source, Signal.Watts, receiver);
    }

    private sealed record Arrival(Broadcast Broadcast, (Reception Reception, Channel? Channel) Result)
    {
        public Reception Reception => Result.Reception;

        public Channel? Channel => Result.Channel;
    }
}

/// <param name="Channel">The channel of the other radio that comes closest to hearing the call.</param>
public sealed record ExpectedReception(LabRadio Radio, Zone Zone, Channel Channel, Reception Reception);
