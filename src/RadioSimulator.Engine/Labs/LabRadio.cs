using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Labs;

/// <summary>One radio of the lab, with its place.</summary>
public sealed class LabRadio : ILabStation
{
    private readonly Lab _lab;

    internal LabRadio(Lab lab, int id, Position position, Radio radio, Codeplug codeplug)
    {
        _lab = lab;
        Id = id;
        Position = position;
        Radio = radio;
        Codeplug = codeplug;
    }

    public int Id { get; }

    public string? Key { get; init; }

    /// <summary>The Radio Alias of the settings, with more to it when another radio of the lab has the same one.</summary>
    public string Name => _lab.NameOf(this);

    public string Alias => Radio.Configuration.General.RadioAlias;

    public int RadioId => Radio.Configuration.General.RadioId;

    public Position Position { get; internal set; }

    /// <summary>The radio itself. New settings replace it, as a restart does.</summary>
    public Radio Radio { get; internal set; }

    /// <summary>The settings that the radio works with.</summary>
    public Codeplug Codeplug { get; internal set; }

    public bool IsOnMap => Stored is null;

    /// <summary>The state to go on with when the radio comes back to the map, or null while it is there.</summary>
    internal SavedRadio? Stored { get; set; }

    /// <summary>The call that this radio plays, or null.</summary>
    public LabCall? Call { get; internal set; }

    /// <summary>What this radio did with the last call of another radio, or null. It stays the same when the lab changes later.</summary>
    public CallResult? LastResult { get; internal set; }
}

/// <summary>One transmission and what every other radio did with it.</summary>
public sealed class LabCall
{
    private readonly Dictionary<LabRadio, Reception> _receptions = [];
    private readonly Dictionary<LabRadio, CallArrival> _arrivals = [];

    internal LabCall(LabRadio caller, Signal signal)
    {
        Caller = caller;
        Signal = signal;
    }

    public LabRadio Caller { get; }

    public Signal Signal { get; }

    public bool IsActive { get; internal set; } = true;

    public IReadOnlyDictionary<LabRadio, Reception> Receptions => _receptions;

    /// <summary>
    /// The result for the places and settings of this moment. After the call it says who would receive the same call now.
    /// A radio that has heard a part and then moved away is a miss here.
    /// </summary>
    public IReadOnlyDictionary<LabRadio, CallArrival> Arrivals => _arrivals;

    /// <summary>The repeaters that send the call on, or would do it now.</summary>
    public IReadOnlyList<CallRelay> Relays { get; internal set; } = [];

    /// <summary>The call goes through a repeater, not from radio to radio.</summary>
    public bool NeedsRelay => Signal.Digital?.TimeSlot is not null;

    /// <summary>The call is over, and something that decides its result has changed since then. So the arrivals are new.</summary>
    public bool IsRecalculated { get; private set; }

    /// <summary>False when the call is over and its caller wouldn't send it again, for example on another channel.</summary>
    public bool IsCurrent { get; internal set; } = true;

    /// <summary>Replaces the result, but not what the radios really did with the call.</summary>
    internal void Recalculate(IReadOnlyList<CallRelay> relays, IEnumerable<(LabRadio Radio, CallArrival Arrival)> arrivals)
    {
        IsRecalculated = true;
        Relays = relays;
        _arrivals.Clear();
        foreach (var (radio, arrival) in arrivals)
        {
            _arrivals[radio] = arrival;
        }
    }

    /// <summary>A radio that heard a part of the call keeps that result.</summary>
    internal void Record(LabRadio radio, CallArrival arrival)
    {
        var reception = arrival.Reception;
        _arrivals[radio] = arrival;
        if (reception.IsHeard || _receptions.GetValueOrDefault(radio) is not { IsHeard: true })
        {
            _receptions[radio] = reception;
            radio.LastResult = new(this, reception);
        }
    }

    internal void Forget(LabRadio radio)
    {
        _receptions.Remove(radio);
        _arrivals.Remove(radio);
    }
}

public sealed record CallResult(LabCall Call, Reception Reception);

/// <param name="Source">The radio or repeater whose signal decided the result.</param>
/// <param name="IsInRange">The signal arrives at the place of the radio, even if the radio doesn't play it.</param>
public sealed record CallArrival(Reception Reception, ILabStation Source, bool IsInRange);

/// <summary>One step of a call to a repeater.</summary>
public sealed record CallRelay(ILabStation From, ILabStation Station);
