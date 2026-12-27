using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.BaseStations;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Labs;

/// <summary>
/// TETRA networks. Base stations with the same MCC and MNC belong to one network, so a call goes to all of them. The radio
/// chooses a station itself, without a frequency in its settings.
/// </summary>
public sealed partial class Lab
{
    public const int MaxBaseStations = 2;

    /// <summary>How long a radio takes to register at a base station. The time is ours.</summary>
    public static readonly TimeSpan RegistrationTime = TimeSpan.FromSeconds(1);

    private static readonly Position[] BaseStationPlaces = [new(5, 1.5), new(5, 10.5)];

    private readonly List<LabBaseStation> _baseStations = [];
    private readonly Dictionary<LabRadio, ITimer> _registrations = [];

    public IReadOnlyList<LabBaseStation> BaseStations => _baseStations;

    public LabBaseStation AddBaseStation(string name, Position position, BaseStationCodeplug codeplug, bool isOn)
    {
        var station = new LabBaseStation(++_lastId, name, position, new BaseStation(codeplug.Configuration, clock), codeplug);
        _baseStations.Add(station);
        station.Station.Changed += Update;
        station.Station.Switch(isOn);
        Update();
        return station;
    }

    /// <summary>Adds a base station with a sample configuration and a free name. It is switched on.</summary>
    public LabBaseStation AddNewBaseStation(string namePattern)
    {
        var number = Enumerable.Range(1, int.MaxValue).First(number => _baseStations.All(station => station.Name != NameOf(namePattern, number)));
        return AddBaseStation(NameOf(namePattern, number), FreePlace(BaseStationPlaces), BaseStationCodeplug.Sample, isOn: true);
    }

    /// <summary>Writes new settings into a base station. It restarts.</summary>
    public void Program(LabBaseStation station, BaseStationCodeplug codeplug)
    {
        var isOn = station.Station.State != BaseStationState.Off;
        Disconnect(station);
        station.Station = new BaseStation(codeplug.Configuration, clock);
        station.Codeplug = codeplug;
        station.Station.Changed += Update;
        station.Station.Switch(isOn);
        Update();
    }

    public void Remove(LabBaseStation station)
    {
        _baseStations.Remove(station);
        Disconnect(station);
        Update();
    }

    /// <summary>The base station that a radio can use, or the one that comes closest. Null when the radio isn't in TMO or the lab has none.</summary>
    public BaseStationCheck? CheckBaseStation(LabRadio radio) =>
        radio.Radio.Channel is { } channel ? ExpectBaseStation(radio, radio.Radio.Configuration, channel) : null;

    /// <summary>The same for a radio with other settings.</summary>
    public BaseStationCheck? ExpectBaseStation(LabRadio radio, RadioConfiguration configuration, Channel channel) =>
        channel.Tetra?.Mode == TetraMode.Tmo
            ? _baseStations.Select(station => Check(radio, configuration.Tetra!, station))
                .MaxBy(check => check.Miss is { } miss ? (int)miss : 100 + (int)check.Quality!.Value)
            : null;

    private BaseStationCheck Check(LabRadio radio, TetraNetwork network, LabBaseStation station)
    {
        var settings = station.Station.Configuration;
        var quality = QualityBetween(radio, station);
        BaseStationMiss? miss = !station.Station.IsReady ? BaseStationMiss.Off
            : (network.Mcc, network.Mnc) != (settings.Mcc, settings.Mnc) ? BaseStationMiss.AnotherNetwork
            : quality is null ? BaseStationMiss.OutOfRange
            : null;
        return new(station, miss, miss is null ? quality : null, $"{network.Mcc}-{network.Mnc}", $"{settings.Mcc}-{settings.Mnc}");
    }

    /// <summary>The weaker one of the two directions counts.</summary>
    private Quality? QualityBetween(LabRadio radio, LabBaseStation station)
    {
        var distance = radio.Position.DistanceTo(station.Position);
        return Worse(
            Rules.Rate(Link.RadioToRepeater, PowerLevel.High, distance), Rules.Rate(Link.RepeaterToRadio, PowerLevel.High, distance));
    }

    /// <summary>Radios in TMO look for a base station, and lose it when it no longer answers.</summary>
    private void UpdateNetwork()
    {
        foreach (var radio in _radios.Where(radio => radio.Radio.Model.Technology == Models.Technology.Tetra))
        {
            var isInTmo = radio.Radio.IsReady && radio.Radio.Channel?.Tetra?.Mode == TetraMode.Tmo;
            if (radio.BaseStation is { } current
                && !(isInTmo && _baseStations.Contains(current) && Check(radio, radio.Radio.Configuration.Tetra!, current).Miss is null))
            {
                radio.BaseStation = null;
                radio.Radio.SetNetwork(false);
            }

            var canRegister = isInTmo && CheckBaseStation(radio) is { Miss: null };
            if (!canRegister)
            {
                StopRegistration(radio);
            }
            else if (radio.BaseStation is null && !_registrations.ContainsKey(radio))
            {
                _registrations[radio] = clock.CreateTimer(_ => Register(radio), null, RegistrationTime, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void Register(LabRadio radio)
    {
        StopRegistration(radio);
        if (CheckBaseStation(radio) is { Miss: null } check)
        {
            radio.BaseStation = check.Station;
            radio.Radio.SetNetwork(true);
        }
    }

    private void StopRegistration(LabRadio radio)
    {
        if (_registrations.Remove(radio, out var timer))
        {
            timer.Dispose();
        }
    }

    /// <summary>Every call in TMO needs a slot at the station of its caller, and one at each other station of the network.</summary>
    private void UpdateBaseStations()
    {
        foreach (var station in _baseStations)
        {
            foreach (var call in station.Calls.Where(call => !call.IsActive || !station.Station.IsReady || call.Caller.BaseStation is null).ToList())
            {
                station.Calls.Remove(call);
                station.Station.EndCall(call.Signal);
            }
        }

        foreach (var call in _calls.Values.Where(call => call.Signal.Tetra?.Mode == TetraMode.Tmo).ToList())
        {
            if (call.Caller.BaseStation is not { } home)
            {
                continue;
            }
            foreach (var station in _baseStations.Where(station => IsSameNetwork(station, home)).OrderBy(station => station != home))
            {
                if (!station.Calls.Contains(call) && station.Station.IsReady && station.Station.Admits(call.Signal))
                {
                    station.Calls.Add(call);
                    if (station.Station.StartCall(call.Signal) is { } stopped)
                    {
                        station.Calls.RemoveAll(other => other != call && other.Signal == stopped);
                    }
                }
            }
        }

        // The network ended these calls, for an emergency or because the station has gone.
        foreach (var call in _calls.Values.Where(call =>
            call.Signal.Tetra?.Mode == TetraMode.Tmo && call.Caller.BaseStation?.Calls.Contains(call) != true).ToList())
        {
            call.Caller.Radio.StopTransmission();
        }
    }

    private static bool IsSameNetwork(LabBaseStation one, LabBaseStation two) =>
        (one.Station.Configuration.Mcc, one.Station.Configuration.Mnc) == (two.Station.Configuration.Mcc, two.Station.Configuration.Mnc);

    private Broadcast FromBaseStation(LabBaseStation station, LabCall call)
    {
        var quality = call.Caller.BaseStation is { } home ? QualityBetween(call.Caller, home) : null;
        return new Broadcast(
            call,
            call.Signal with { FrequencyMhz = station.Station.Configuration.TxFrequencyMhz },
            receiver => Worse(quality, Rules.Rate(Link.RepeaterToRadio, PowerLevel.High, station.Position.DistanceTo(receiver))),
            station);
    }

    /// <summary>A radio hears a call in TMO only through the base station where it is registered.</summary>
    private static Reception CheckRegistration(LabRadio radio, Broadcast broadcast, Reception reception)
    {
        if (broadcast.Station is not { } station || station == radio.BaseStation
            || reception.Miss is MissReason.RadioOff or MissReason.UnprogrammedChannel or MissReason.DifferentTechnology or MissReason.DifferentTetraMode)
        {
            return reception;
        }
        var (sent, own) = (station.Station.Configuration, radio.Radio.Configuration.Tetra!);
        return new(MissReason.NotRegistered, null, $"{sent.Mcc}-{sent.Mnc}", $"{own.Mcc}-{own.Mnc}");
    }

    private RepeaterAnswer AskNetwork(LabRadio radio, Channel channel, Contact contact) =>
        radio.BaseStation is not { } station ? RepeaterAnswer.None
        : station.Station.Admits(Signal.For(radio.Radio, channel, contact)) ? RepeaterAnswer.Ready
        : RepeaterAnswer.SlotBusy;

    /// <summary>Who would hear a call in TMO, if the caller had other settings.</summary>
    private IReadOnlyList<ExpectedReception> ExpectInNetwork(LabRadio caller, RadioConfiguration configuration, Channel channel, Signal signal)
    {
        if (ExpectBaseStation(caller, configuration, channel) is not { Miss: null } home)
        {
            return [];
        }
        return [.. _radios.Where(other => other != caller).Select(other => (
            from zone in other.Radio.Configuration.Zones
            from item in zone.Channels
            let station = ExpectBaseStation(other, other.Radio.Configuration, item)
            let isReached = station is { Miss: null } && IsSameNetwork(station.Station, home.Station)
            let quality = isReached ? Worse(home.Quality, station!.Quality) : Quality.Good
            let judged = Receiver.Judge(signal, quality, new Listener(other.Radio.Configuration, item, false, false))
            let isMissing = !isReached && item.Tetra?.Mode == TetraMode.Tmo
            let own = other.Radio.Configuration.Tetra
            let reception = isMissing ? new(MissReason.NotRegistered, null, home.StationNetwork, $"{own.Mcc}-{own.Mnc}") : judged
            select new ExpectedReception(other, zone, item, reception)).MaxBy(result => Rank(result.Reception))!)];
    }

    private void Disconnect(LabBaseStation station)
    {
        station.Station.Changed -= Update;
        station.Station.Dispose();
        station.Calls.Clear();
        foreach (var radio in _radios.Where(radio => radio.BaseStation == station))
        {
            radio.BaseStation = null;
            radio.Radio.SetNetwork(false);
        }
    }
}
