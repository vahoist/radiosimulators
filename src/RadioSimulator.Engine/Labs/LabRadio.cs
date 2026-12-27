using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Labs;

/// <summary>One radio of the lab, with its name and place.</summary>
public sealed class LabRadio : ILabStation
{
    internal LabRadio(int id, string name, Position position, Radio radio, Codeplug codeplug)
    {
        Id = id;
        Name = name;
        Position = position;
        Radio = radio;
        Codeplug = codeplug;
    }

    public int Id { get; }

    public string Name { get; internal set; }

    public Position Position { get; internal set; }

    /// <summary>The radio itself. New settings replace it, as a restart does.</summary>
    public Radio Radio { get; internal set; }

    /// <summary>The settings that the radio works with.</summary>
    public Codeplug Codeplug { get; internal set; }

    /// <summary>The TETRA base station where this radio is registered, or null.</summary>
    public LabBaseStation? BaseStation { get; internal set; }

    /// <summary>The call that this radio plays, or null.</summary>
    public LabCall? Call { get; internal set; }

    /// <summary>What this radio did with the last call of another radio, or null.</summary>
    public CallResult? LastResult { get; internal set; }
}

/// <summary>One transmission and what every other radio did with it.</summary>
public sealed class LabCall
{
    private readonly Dictionary<LabRadio, Reception> _receptions = [];

    internal LabCall(LabRadio caller, Signal signal)
    {
        Caller = caller;
        Signal = signal;
    }

    public LabRadio Caller { get; }

    public Signal Signal { get; }

    public bool IsActive { get; internal set; } = true;

    public IReadOnlyDictionary<LabRadio, Reception> Receptions => _receptions;

    /// <summary>A radio that heard a part of the call keeps that result.</summary>
    internal void Record(LabRadio radio, Reception reception)
    {
        if (reception.IsHeard || _receptions.GetValueOrDefault(radio) is not { IsHeard: true })
        {
            _receptions[radio] = reception;
            radio.LastResult = new(this, reception);
        }
    }

    internal void Forget(LabRadio radio) => _receptions.Remove(radio);
}

public sealed record CallResult(LabCall Call, Reception Reception);
