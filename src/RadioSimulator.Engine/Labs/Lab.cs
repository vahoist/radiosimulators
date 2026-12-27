using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Labs;

/// <summary>Several radios that share the air. After every change it decides again who hears whom.</summary>
public sealed class Lab(TimeProvider clock) : IDisposable
{
    /// <summary>How long an alarm sounds before the first radio that hears it confirms it. The time is ours.</summary>
    public static readonly TimeSpan AlarmTime = TimeSpan.FromSeconds(3);

    private readonly List<LabRadio> _radios = [];

    /// <summary>The transmissions of this moment, by their caller.</summary>
    private readonly Dictionary<LabRadio, LabCall> _calls = [];

    private readonly Dictionary<LabRadio, ITimer> _alarms = [];
    private int _lastId;
    private bool _isUpdating;
    private bool _mustRepeat;

    /// <summary>Something that the user can see may have changed.</summary>
    public event Action? Changed;

    public IReadOnlyList<LabRadio> Radios => _radios;

    /// <summary>The newest transmission, which can already be over, or null.</summary>
    public LabCall? LastCall { get; private set; }

    public QualityRules Rules { get; } = QualityRules.Default;

    public LabRadio AddRadio(string name, Position position, RadioModel model, RadioConfiguration configuration)
    {
        var radio = new LabRadio(++_lastId, name, position, new Radio(model, configuration, clock));
        _radios.Add(radio);
        Connect(radio);
        Update();
        return radio;
    }

    /// <summary>Writes new settings into a radio. It keeps its place, and it is off until somebody turns it on.</summary>
    public void Replace(LabRadio radio, RadioModel model, RadioConfiguration configuration)
    {
        Disconnect(radio);
        radio.Radio = new Radio(model, configuration, clock);
        radio.LastResult = null;
        Connect(radio);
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

    public void Rename(LabRadio radio, string name)
    {
        radio.Name = name;
        Changed?.Invoke();
    }

    public void Move(LabRadio radio, Position position)
    {
        radio.Position = position;
        Update();
    }

    public void Dispose()
    {
        foreach (var radio in _radios)
        {
            Disconnect(radio);
        }
        _radios.Clear();
    }

    private void Connect(LabRadio radio) => radio.Radio.Changed += Update;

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
                var broadcasts = _calls.Values.Select(FromRadio).ToList();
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
        Changed?.Invoke();
    }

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
        call, call.Signal, receiver => Rules.Rate(Link.RadioToRadio, call.Signal.Power, call.Caller.Position.DistanceTo(receiver)));

    private void UpdateReceiver(LabRadio radio, IReadOnlyList<Broadcast> broadcasts)
    {
        if (radio.Radio.State != RadioState.Receiving)
        {
            radio.Call = null;
        }

        // One call can arrive twice, for example from a radio and from its repeater. The better result counts.
        var results = broadcasts
            .Where(broadcast => broadcast.Call.Caller != radio)
            .Select(broadcast => new Arrival(broadcast, Receiver.Judge(broadcast.Signal, broadcast.QualityAt(radio.Position), radio.Radio)))
            .GroupBy(arrival => arrival.Broadcast.Call)
            .Select(arrivals => arrivals.MaxBy(arrival => arrival.Rank)!)
            .ToList();
        // A radio stays with the call that it already plays.
        var played = results.Where(result => result.Reception.IsHeard)
            .MaxBy(result => result.Broadcast.Call == radio.Call ? 1 : 0);

        foreach (var result in results)
        {
            result.Broadcast.Call.Record(
                radio, result.Reception.IsHeard && result != played ? new(MissReason.InAnotherCall) : result.Reception);
        }
        SetActivity(radio.Radio, played is null ? results : []);
        Play(radio, played);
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
        return arrival.Broadcast.Signal is { Digital: { } digital } signal
            ? new(
                digital.CallType,
                digital.CallerId,
                IsEncrypted: digital.Privacy is not null,
                IsEmergency: signal.IsEmergency,
                GroupId: digital.CallType == CallType.Group ? digital.CalledId : null,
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

    /// <summary>A signal at the place where it leaves an antenna.</summary>
    private sealed record Broadcast(LabCall Call, Signal Signal, Func<Position, Quality?> QualityAt);

    private sealed record Arrival(Broadcast Broadcast, (Reception Reception, Channel? Channel) Result)
    {
        public Reception Reception => Result.Reception;

        public Channel? Channel => Result.Channel;

        /// <summary>Orders results from a clear miss to the best voice.</summary>
        public int Rank => Reception.Miss is { } miss ? (int)miss : 100 + (int)Reception.Quality!.Value;
    }
}
