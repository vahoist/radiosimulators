using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.BaseStations;

namespace RadioSimulator.Engine.Labs;

/// <summary>One TETRA base station of the lab, with its name and place.</summary>
public sealed class LabBaseStation : ILabStation
{
    internal LabBaseStation(int id, string name, Position position, BaseStation station, BaseStationCodeplug codeplug)
    {
        Id = id;
        Name = name;
        Position = position;
        Station = station;
        Codeplug = codeplug;
    }

    public int Id { get; }

    public string Name { get; internal set; }

    public Position Position { get; internal set; }

    /// <summary>The base station itself. New settings replace it, as a restart does.</summary>
    public BaseStation Station { get; internal set; }

    public BaseStationCodeplug Codeplug { get; internal set; }

    public bool IsOnMap { get; internal set; } = true;

    /// <summary>Whether the base station was on when it left the map.</summary>
    internal bool WasOn { get; set; }

    /// <summary>The calls that the base station sends on.</summary>
    internal List<LabCall> Calls { get; } = [];
}

/// <summary>Why a radio can't use a base station, in the order of the checks. A later reason is closer to success.</summary>
public enum BaseStationMiss
{
    /// <summary>It is off or still starting.</summary>
    Off,

    /// <summary>The network codes MCC and MNC differ.</summary>
    AnotherNetwork,

    OutOfRange,
}

/// <param name="Miss">Null when the radio can use the base station.</param>
/// <param name="RadioNetwork">The MCC and MNC of the radio.</param>
/// <param name="StationNetwork">The MCC and MNC of the base station.</param>
public sealed record BaseStationCheck(
    LabBaseStation Station, BaseStationMiss? Miss, string RadioNetwork, string StationNetwork);
