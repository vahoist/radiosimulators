using RadioSimulator.Engine.BaseStations;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>Devices that are in the list, but not on the map.</summary>
public class DeviceListTests
{
    private readonly TestLab _lab = new();

    private Lab Lab => _lab.Lab;

    [Fact]
    public void A_radio_off_the_map_hears_nothing_and_comes_back_as_it_was()
    {
        var (caller, radio, last) = (_lab.Add(1), _lab.Add(2, 1), _lab.Add(3));
        radio.Radio.TurnChannelKnob(2);
        radio.Radio.TurnChannelKnob(1);

        Assert.True(Lab.SetOnMap(radio, false));
        caller.Talk();

        Assert.DoesNotContain(radio, Lab.LastCall!.Receptions.Keys);
        Assert.Equal([caller, last], Lab.Stations);
        Assert.Equal([caller, radio, last], Lab.Devices);

        Assert.True(Lab.SetOnMap(radio, true));
        _lab.Clock.Advance(Radio.StartUpTime);

        Assert.Equal([caller, radio, last], Lab.Stations);
        Assert.Equal((5, new Position(1, 0), RadioState.Receiving), (radio.Radio.Volume, radio.Position, radio.Radio.State));
    }

    [Fact]
    public void A_caller_that_leaves_the_map_ends_its_call()
    {
        var (caller, receiver) = (_lab.Add(1), _lab.Add(2));
        caller.Talk();

        Lab.SetOnMap(caller, false);

        Assert.Null(Lab.LastCall);
        Assert.Equal(RadioState.Idle, receiver.Radio.State);
    }

    [Fact]
    public void Repeaters_and_base_stations_keep_their_power()
    {
        var (repeater, station) = (Lab.AddNewRepeater("Repeater {0}"), Lab.AddNewBaseStation("Base {0}"));
        station.Station.Switch(false);

        foreach (var isOnMap in new[] { false, true })
        {
            Lab.SetOnMap(repeater, isOnMap);
            Lab.SetOnMap(station, isOnMap);
            Assert.Equal(isOnMap ? RepeaterState.StartingUp : RepeaterState.Off, repeater.Repeater.State);
        }

        Assert.Equal(BaseStationState.Off, station.Station.State);
    }

    [Fact]
    public void A_full_map_leaves_new_devices_in_the_list()
    {
        for (var count = 0; count < Lab.MaxRadios; count++)
        {
            Lab.AddNewRadio("Radio {0}", RadioModels.All[0]);
        }

        var extra = Lab.AddNewRadio("Radio {0}", RadioModels.All[0]);

        Assert.Equal("Radio 9", extra.Name);
        Assert.False(extra.IsOnMap);
        Assert.False(Lab.SetOnMap(extra, true));
        Lab.SetOnMap(Lab.Radios[0], false);
        Assert.True(Lab.SetOnMap(extra, true));
        Assert.NotEqual(RadioState.Off, extra.Radio.State);
        Assert.Equal(Lab.MaxRadios + 1, Lab.Devices.Count);
        Assert.Equal(9, Lab.Devices.OfType<LabRadio>().Select(radio => radio.Radio.Configuration.General.RadioId).Distinct().Count());
    }

    [Fact]
    public void A_device_off_the_map_can_be_programmed_saved_and_removed()
    {
        var (radio, repeater, station) = (_lab.Add(1), Lab.AddNewRepeater("Repeater {0}"), Lab.AddNewBaseStation("Base {0}"));
        foreach (var device in Lab.Devices)
        {
            Lab.SetOnMap(device, false);
        }

        Lab.Program(radio, TestLab.Codeplug("DP4400e", "student-1.json", ("general.radioId", "77")));
        Lab.Program(repeater, repeater.Codeplug);
        Lab.Program(station, station.Codeplug);
        var (file, problems) = LabFile.Read(LabFile.Of(Lab).ToJson());

        Assert.Empty(problems);
        using var opened = new Lab(_lab.Clock);
        opened.Open(file!);
        Assert.Empty(opened.Stations);
        Assert.Equal(3, opened.Devices.Count);
        Assert.Equal(LabFile.Of(Lab).ToJson(), LabFile.Of(opened).ToJson());
        var copy = opened.Devices.OfType<LabRadio>().Single();
        Assert.Equal(77, copy.Radio.Configuration.General.RadioId);
        opened.SetOnMap(copy, true);
        Assert.Equal(5, copy.Radio.Volume);

        opened.Remove(copy);
        opened.Remove(opened.Devices[0]);
        Assert.Single(opened.Devices);
    }

    [Fact]
    public void A_file_can_have_more_devices_than_the_map_holds()
    {
        for (var count = 0; count < Lab.MaxRadios + 2; count++)
        {
            Lab.AddNewRadio("Radio {0}", RadioModels.All[0]);
        }
        var json = LabFile.Of(Lab).ToJson();

        Assert.Empty(LabFile.Read(json).Problems);
        Assert.NotEmpty(LabFile.Read(json.Replace("\"onMap\": false", "\"onMap\": true")).Problems);
    }
}
