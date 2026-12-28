using RadioSimulator.Engine.BaseStations;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Labs;

/// <summary>
/// The list of all programmed devices. The user chooses which of them are on the map. Only those are on the air, and the
/// others keep their settings, place and power for later.
/// </summary>
public sealed partial class Lab
{
    /// <summary>The number is ours. It keeps the saved lab small.</summary>
    public const int MaxDevices = 30;

    private readonly List<ILabStation> _devices = [];

    /// <summary>Every programmed device, also those that aren't on the map: the radios, the repeaters and the base stations.</summary>
    public IReadOnlyList<ILabStation> Devices =>
        [.. _devices.OfType<LabRadio>(), .. _devices.OfType<LabRepeater>(), .. _devices.OfType<LabBaseStation>()];

    /// <summary>Whether one more device of this kind fits on the map.</summary>
    public bool HasRoomFor(ILabStation device) => device switch
    {
        LabRadio => _radios.Count < MaxRadios,
        LabRepeater => _repeaters.Count < MaxRepeaters,
        _ => _baseStations.Count < MaxBaseStations,
    };

    /// <summary>Puts a device on the map, or takes it away. It comes back at the same place and with the same power.</summary>
    /// <returns>False when the map has no room for it.</returns>
    public bool SetOnMap(ILabStation device, bool isOnMap)
    {
        if (device.IsOnMap == isOnMap)
        {
            return true;
        }
        if (isOnMap && !HasRoomFor(device))
        {
            return false;
        }
        if (isOnMap)
        {
            Show(device, true);
        }
        else
        {
            Hide(device);
            Update();
        }
        return true;
    }

    public void Remove(ILabStation device)
    {
        if (device.IsOnMap)
        {
            Hide(device);
        }
        _devices.Remove(device);
        Update();
    }

    /// <param name="isOnMap">False leaves the device in the list, where it already is.</param>
    private void Show(ILabStation device, bool isOnMap)
    {
        // The order on the screen is always the same, whichever device comes first.
        switch (isOnMap ? device : null)
        {
            case LabRadio radio:
                var stored = radio.Stored!;
                radio.Stored = null;
                Insert(_radios, radio);
                SetPower(radio.Radio, stored.IsOn, stored.Volume);
                Connect(radio);
                break;
            case LabRepeater repeater:
                repeater.IsOnMap = true;
                Insert(_repeaters, repeater);
                repeater.Repeater.Changed += Update;
                repeater.Repeater.Switch(repeater.WasOn);
                break;
            case LabBaseStation station:
                station.IsOnMap = true;
                Insert(_baseStations, station);
                station.Station.Changed += Update;
                station.Station.Switch(station.WasOn);
                break;
        }
        Update();

        static void Insert<T>(List<T> stations, T station) where T : ILabStation =>
            stations.Insert(stations.Count(other => other.Id < station.Id), station);
    }

    /// <summary>Takes a device off the air. A new and switched off one replaces it, so none of its timers goes on.</summary>
    private void Hide(ILabStation device)
    {
        switch (device)
        {
            case LabRadio radio:
                var stored = SavedRadio.Of(radio) with { IsOnMap = false };
                _radios.Remove(radio);
                Disconnect(radio);
                LastCall?.Forget(radio);
                if (LastCall?.Caller == radio)
                {
                    LastCall = null;
                }
                radio.LastResult = null;
                radio.Stored = stored;
                radio.Radio = CreateRadio(stored);
                break;
            case LabRepeater repeater:
                repeater.WasOn = repeater.Repeater.State != RepeaterState.Off;
                repeater.IsOnMap = false;
                _repeaters.Remove(repeater);
                Disconnect(repeater);
                repeater.Repeater = new Repeater(repeater.Repeater.Model, repeater.Codeplug.Configuration, clock);
                break;
            case LabBaseStation station:
                station.WasOn = station.Station.State != BaseStationState.Off;
                station.IsOnMap = false;
                _baseStations.Remove(station);
                Disconnect(station);
                station.Station = new BaseStation(station.Codeplug.Configuration, clock);
                break;
        }
    }

    private Radio CreateRadio(SavedRadio saved) =>
        new(saved.Model, saved.Codeplug.Configuration, clock, saved.ZoneIndex, saved.ChannelPosition);
}
