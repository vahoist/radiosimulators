using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.BaseStations;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Labs;

public class TetraLabTests
{
    private readonly TestLab _lab = new();

    [Fact]
    public void Radios_in_dmo_hear_their_group()
    {
        var (one, two) = (Add(1), Add(2, 1));
        var other = Add(3, 1);
        other.Radio.TurnChannelKnob(2);

        one.Talk();

        Assert.Equal(new IncomingCall(CallType.Group, 1, GroupId: 100), two.Radio.IncomingCall);
        Assert.Equal(new Reception(null, Quality.Good), two.LastResult!.Reception);
        Assert.Equal(MissReason.AnotherGroup, other.LastResult!.Reception.Miss);
        // The frequency is the same, so the other group has to wait.
        other.Talk();
        Assert.Equal(TransmitBlock.ChannelBusy, other.Radio.TransmitBlock);

        one.StopTalking();
        Assert.Equal(RadioState.Idle, two.Radio.State);
    }

    [Fact]
    public void An_individual_call_reaches_one_radio()
    {
        var (one, two, three) = (Add(1), Add(2, 1), Add(3, 1));
        one.Radio.PressKey(RadioKey.Digit2);

        one.Talk();

        Assert.Equal(new IncomingCall(CallType.Private, 1), two.Radio.IncomingCall);
        Assert.Equal(MissReason.AnotherRadio, three.LastResult!.Reception.Miss);
    }

    [Theory]
    [InlineData("frequencyMhz", "416", MissReason.DifferentFrequency)]
    [InlineData(null, null, MissReason.OutOfRange, 7)]
    public void A_radio_with_other_settings_misses_the_call(string? field, string? value, MissReason miss, double kilometres = 1)
    {
        var one = Add(1);
        var two = Add(2, kilometres, field is null ? [] : [($"{TestLab.FirstChannel}.{field}", value)]);

        one.Talk();

        Assert.Equal(miss, two.LastResult!.Reception.Miss);
    }

    [Fact]
    public void Dmo_does_not_reach_tmo()
    {
        var (one, two) = (Add(1), Add(2, 1));
        two.Click(ControlKind.Side1);

        one.Talk();

        Assert.Equal(new Reception(MissReason.DifferentTetraMode, null, TetraMode.Dmo, TetraMode.Tmo), two.LastResult!.Reception);
    }

    [Fact]
    public void Tetra_and_dmr_never_hear_each_other()
    {
        var tetra = Add(1);
        var dmr = _lab.Add(2, 1);

        tetra.Talk();
        Assert.Equal(new Reception(MissReason.DifferentTechnology, null, Technology.Tetra, Technology.Dmr), dmr.LastResult!.Reception);
        tetra.StopTalking();
        dmr.Talk();
        Assert.Equal(new Reception(MissReason.DifferentTechnology, null, Technology.Dmr, Technology.Tetra), tetra.LastResult!.Reception);
    }

    [Fact]
    public void An_emergency_reaches_the_group_and_is_confirmed()
    {
        var (one, two) = (Add(1), Add(2, 1));

        one.Radio.Press(ControlKind.Emergency);
        _lab.Clock.Advance(TimeSpan.FromSeconds(0.6));
        one.Radio.Release(ControlKind.Emergency);

        Assert.True(two.Radio.IncomingCall!.IsEmergency);
        _lab.Clock.Advance(Lab.AlarmTime);
        Assert.Equal(RadioState.Idle, one.Radio.State);
    }

    [Fact]
    public void The_programming_window_says_who_would_hear_a_dmo_call()
    {
        var (one, _) = (Add(1), Add(2, 1));

        var result = Assert.Single(_lab.Lab.Expect(one, one.Codeplug, 0, 0));

        Assert.True(result.Reception.IsHeard);
    }

    [Fact]
    public void A_radio_registers_at_a_base_station_and_loses_it()
    {
        var radio = AddInTmo(1);
        Assert.True(radio.Radio.IsOutOfService);

        var station = AddStation();
        Assert.Null(radio.BaseStation);
        Pass(Lab.RegistrationTime);
        Assert.Equal((station, false), (radio.BaseStation, radio.Radio.IsOutOfService));

        station.Station.Switch(false);
        Assert.True(radio.Radio.IsOutOfService);
        Assert.Equal(BaseStationMiss.Off, _lab.Lab.CheckBaseStation(radio)!.Miss);
    }

    [Theory]
    [InlineData("mnc", "2", 1, BaseStationMiss.AnotherNetwork)]
    [InlineData("mcc", "255", 1, BaseStationMiss.AnotherNetwork)]
    [InlineData(null, null, 20, BaseStationMiss.OutOfRange)]
    public void A_radio_does_not_register(string? field, string? value, double kilometres, BaseStationMiss miss)
    {
        var radio = AddInTmo(1, 0, field is null ? [] : [($"tetra.{field}", value)]);
        // The map ends at 20 km, and the diagonal is longer.
        AddStation(kilometres, y: miss == BaseStationMiss.OutOfRange ? 12 : 0);
        Pass(Lab.RegistrationTime * 2);

        Assert.Null(radio.BaseStation);
        Assert.Equal(miss, _lab.Lab.CheckBaseStation(radio)!.Miss);
        radio.Talk();
        Assert.Equal(TransmitBlock.NoNetwork, radio.Radio.TransmitBlock);
    }

    [Fact]
    public void The_base_station_carries_calls_farther_than_dmo()
    {
        AddStation(8);
        var (one, two, unregistered) = (AddInTmo(1), AddInTmo(2, 16), AddInTmo(3, 16, ("tetra.mnc", "2")));
        Pass(Lab.RegistrationTime);

        one.Talk();

        Assert.Equal(new IncomingCall(CallType.Group, 1, GroupId: 100), two.Radio.IncomingCall);
        Assert.Equal(new Reception(MissReason.NotRegistered, null, "1-1", "1-2"), unregistered.LastResult!.Reception);
        Assert.Equal(ChannelActivity.None, unregistered.Radio.ChannelActivity);
    }

    [Fact]
    public void Two_base_stations_with_the_same_codes_are_one_network()
    {
        AddStation();
        AddStation(20);
        var (one, two) = (AddInTmo(1), AddInTmo(2, 20));
        Pass(Lab.RegistrationTime);
        Assert.NotEqual(one.BaseStation, two.BaseStation);

        one.Talk();

        Assert.Equal(RadioState.Receiving, two.Radio.State);
        Assert.Equal(2, _lab.Lab.BaseStations.Count(station => station.Station.CallSlots[0].Call is not null));
    }

    [Fact]
    public void Three_calls_fill_the_base_station_and_an_emergency_makes_room()
    {
        var station = AddStation();
        var radios = Enumerable.Range(1, 7).Select(id => AddInTmo(id)).ToList();
        Pass(Lab.RegistrationTime);
        Call(radios[0], RadioKey.Digit2);
        Call(radios[2], RadioKey.Digit4);
        Call(radios[4], RadioKey.Digit6);
        Assert.All(station.Station.CallSlots, slot => Assert.NotNull(slot.Call));

        radios[6].Talk();
        Assert.Equal(TransmitBlock.NetworkBusy, radios[6].Radio.TransmitBlock);
        radios[6].StopTalking();

        radios[6].Radio.Press(ControlKind.Emergency);
        Pass(TimeSpan.FromSeconds(0.6));
        radios[6].Radio.Release(ControlKind.Emergency);

        // The first call has to end. Its caller then hears the emergency.
        Assert.Equal((RadioState.SendingEmergency, RadioState.Receiving), (radios[6].Radio.State, radios[0].Radio.State));
        Assert.True(radios[1].Radio.IncomingCall!.IsEmergency);
        Assert.Equal(new IncomingCall(CallType.Private, 3), radios[3].Radio.IncomingCall);

        static void Call(LabRadio radio, RadioKey digit)
        {
            radio.Radio.PressKey(digit);
            radio.Talk();
        }
    }

    [Fact]
    public void A_slot_is_kept_for_the_answer()
    {
        var station = AddStation();
        var (one, two) = (AddInTmo(1), AddInTmo(2, 1));
        Pass(Lab.RegistrationTime);
        one.Talk();
        one.StopTalking();
        var slot = station.Station.CallSlots[0];
        Assert.Equal((null, 100), (slot.Call, slot.LastCall!.Target!.CalledId));

        two.Talk();
        Assert.Equal(2, slot.Call!.Target!.CallerId);
        two.StopTalking();
        Pass(station.Station.Configuration.CallHangTime);
        Assert.Null(slot.LastCall);
    }

    [Fact]
    public void A_call_ends_when_the_base_station_goes_off()
    {
        var station = AddStation();
        var (one, two) = (AddInTmo(1), AddInTmo(2, 1));
        Pass(Lab.RegistrationTime);
        one.Talk();

        station.Station.Switch(false);

        Assert.Equal((RadioState.Idle, RadioState.Idle), (one.Radio.State, two.Radio.State));
        Assert.Equal(RadioTone.TalkProhibit, one.Radio.ContinuousTone);
    }

    [Fact]
    public void A_network_ends_with_its_removed_station()
    {
        var station = AddStation();
        var radio = AddInTmo(1);
        Pass(Lab.RegistrationTime);

        _lab.Lab.Remove(station);

        Assert.True(radio.Radio.IsOutOfService);
        Assert.Null(_lab.Lab.CheckBaseStation(radio));
    }

    [Fact]
    public void The_programming_window_says_who_would_hear_a_tmo_call()
    {
        var (one, two) = (Add(1), Add(2, 1, ("tetra.mnc", "2")));
        Assert.Empty(_lab.Lab.Expect(one, one.Codeplug, 1, 0));

        AddStation();
        Assert.Equal(MissReason.NotRegistered, Assert.Single(_lab.Lab.Expect(one, one.Codeplug, 1, 0)).Reception.Miss);

        _lab.Lab.Program(two, one.Codeplug);
        Assert.True(Assert.Single(_lab.Lab.Expect(one, one.Codeplug, 1, 0)).Reception.IsHeard);
    }

    [Fact]
    public void A_saved_lab_keeps_its_base_station()
    {
        var station = AddStation(3);
        _lab.Lab.Rename(station, "TETRA mast");
        _lab.Lab.Move(station, new(4, 5));

        var other = new TestLab();
        other.Lab.Open(LabFile.Read(LabFile.Of(_lab.Lab).ToJson()).File!);

        var opened = Assert.Single(other.Lab.BaseStations);
        Assert.Equal(("TETRA mast", new Position(4, 5), 1), (opened.Name, opened.Position, opened.Station.Configuration.Mnc));
    }

    [Fact]
    public void A_mistake_in_the_settings_of_a_base_station_is_found()
    {
        var json = JsonEditor.Change(BaseStationCodeplug.SampleJson, "general.mnc", "20000");

        Assert.Equal("general.mnc", Assert.Single(BaseStationCodeplug.Read(json).Problems).Path);
    }

    [Fact]
    public void Messages_reach_a_group_and_one_radio()
    {
        var (one, two, far) = (Add(1), Add(2, 1), Add(3, 7));

        // Message, New Msg, Status Msg, "On my way", Class
        Choose(one, 1, 0, 0, 0, 0);
        Assert.Equal((1, "Class"), (Assert.Single(two.Radio.Inbox).Status, two.Radio.Inbox[0].Group!.Name));
        Assert.Empty(far.Radio.Inbox);
        Assert.Equal(NoticeKind.MessageSent, one.Radio.Notice!.Kind);

        // The same to Student 2, and then to Student 1, which isn't there.
        Choose(one, 1, 0, 0, 0, 3);
        Assert.Null(two.Radio.Inbox[0].Group);
        Choose(two, 1, 0, 0, 0, 2);
        Assert.Single(one.Radio.Inbox);
        _lab.Lab.Remove(one);
        Choose(two, 1, 0, 0, 0, 2);
        Assert.Equal(NoticeKind.MessageNotSent, two.Radio.Notice!.Kind);
    }

    [Fact]
    public void Messages_in_tmo_need_the_network()
    {
        var (one, two) = (AddInTmo(1), AddInTmo(2, 1));
        Choose(one, 1, 0, 0, 0, 0);
        Assert.Equal(NoticeKind.MessageNotSent, one.Radio.Notice!.Kind);

        AddStation();
        Pass(Lab.RegistrationTime);
        Choose(one, 1, 0, 0, 0, 0);

        Assert.Single(two.Radio.Inbox);
    }

    [Fact]
    public void Hp785_radios_send_messages_through_a_repeater()
    {
        var (one, two) = (_lab.Add("HP785", "hytera-hp785.json", 1), _lab.Add("HP785", "hytera-hp785.json", 2, 1));
        one.Radio.SelectZone(1);
        two.Radio.SelectZone(1);
        Send();
        Assert.Equal(NoticeKind.MessageNotSent, one.Radio.Notice!.Kind);

        _lab.Lab.AddNewRepeater("Repeater {0}");
        Pass(RadioSimulator.Engine.Repeaters.Repeater.StartUpTime);
        Send();
        Assert.Equal("G", Assert.Single(two.Radio.Inbox).Text);

        void Send()
        {
            Choose(one, 3, 0, 0);
            Type(one, RadioKey.Digit4, RadioKey.MenuOk);
        }
    }

    /// <summary>Opens the menu and selects one row after another.</summary>
    private static void Choose(LabRadio radio, params int[] path)
    {
        radio.Radio.CloseMenu();
        Type(radio, [RadioKey.MenuOk, .. path.SelectMany(index => Enumerable.Repeat(RadioKey.Down, index).Append(RadioKey.MenuOk))]);
    }

    private static void Type(LabRadio radio, params RadioKey[] keys)
    {
        foreach (var key in keys)
        {
            radio.Radio.PressKey(key);
            radio.Radio.ReleaseKey(key);
        }
    }

    private LabBaseStation AddStation(double kilometres = 0, double y = 0)
    {
        var station = _lab.Lab.AddBaseStation("Base", new(kilometres, y), BaseStationCodeplug.Sample, isOn: true);
        Pass(BaseStation.StartUpTime);
        return station;
    }

    /// <summary>The folder "Network" is for TMO.</summary>
    private LabRadio AddInTmo(int id, double kilometres = 0, params (string, string?)[] changes)
    {
        var radio = Add(id, kilometres, changes);
        radio.Radio.SelectZone(1);
        return radio;
    }

    private void Pass(TimeSpan time) => _lab.Clock.Advance(time);

    private LabRadio Add(int id, double kilometres = 0, params (string, string?)[] changes) =>
        _lab.Add("PT580H Plus", "hytera-pt580h-plus.json", id, kilometres, changes);
}
