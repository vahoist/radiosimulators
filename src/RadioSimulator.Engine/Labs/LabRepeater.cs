using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Labs;

/// <summary>Something with a place on the map of the lab.</summary>
public interface ILabStation
{
    /// <summary>Stays the same as long as the station is in the lab, even after new settings.</summary>
    int Id { get; }

    /// <summary>The name that the checks of an exercise use, or null. The user doesn't see it.</summary>
    string? Key { get; }

    string Name { get; }

    Position Position { get; }

    /// <summary>False while the device waits in the list of the lab. Then it is off, keeps its settings, and takes no part in calls.</summary>
    bool IsOnMap { get; }
}

/// <summary>One repeater of the lab, with its name and place.</summary>
public sealed class LabRepeater : ILabStation
{
    internal LabRepeater(int id, string name, Position position, Repeater repeater, RepeaterCodeplug codeplug)
    {
        Id = id;
        Name = name;
        Position = position;
        Repeater = repeater;
        Codeplug = codeplug;
    }

    public int Id { get; }

    public string? Key { get; init; }

    public string Name { get; internal set; }

    public Position Position { get; internal set; }

    /// <summary>The repeater itself. New settings replace it, as a restart does.</summary>
    public Repeater Repeater { get; internal set; }

    public RepeaterCodeplug Codeplug { get; internal set; }

    public bool IsOnMap { get; internal set; } = true;

    /// <summary>Whether the repeater was on when it left the map.</summary>
    internal bool WasOn { get; set; }

    /// <summary>The calls that the repeater sends on.</summary>
    internal List<LabCall> Calls { get; } = [];
}

/// <summary>Why a radio can't use a repeater, in the order of the checks. A later reason is closer to success.</summary>
public enum RepeaterMiss
{
    /// <summary>It is off or still starting.</summary>
    Off,

    /// <summary>The radio transmits on a frequency that the repeater doesn't receive.</summary>
    DifferentUplink,

    /// <summary>The repeater transmits on a frequency that the radio doesn't receive.</summary>
    DifferentDownlink,

    OutOfRange,
    DifferentColorCode,

    /// <summary>The repeater refuses the radio, because of its RAS key or its ID.</summary>
    AccessRefused,
}

/// <param name="Miss">Null when the radio can use the repeater.</param>
/// <param name="RadioValue">The setting of the radio that decided it, when there is one.</param>
/// <param name="RepeaterValue">The setting of the repeater.</param>
/// <param name="Access">Why the repeater refuses the radio, or null.</param>
public sealed record RepeaterCheck(
    LabRepeater Repeater, RepeaterMiss? Miss, object? RadioValue = null, object? RepeaterValue = null, AccessProblem? Access = null);
