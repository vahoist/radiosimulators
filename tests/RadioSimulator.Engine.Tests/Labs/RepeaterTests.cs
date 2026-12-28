using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>Calls through a repeater. The sections are from the CPS help, MN006055A01-AB.</summary>
public class RepeaterTests
{
    private const string Section = "Section";
    private const string Channel = TestLab.RepeaterChannel;
    private const string Slot = Channel + ".timeSlot";
    private const string Contact = Channel + ".contact";

    private readonly TestLab _lab = new();

    private RepeaterConfiguration Settings => RepeaterCodeplug.Sample.Configuration;

    [Fact]
    public void Radios_out_of_direct_range_talk_through_the_repeater()
    {
        var repeater = AddRepeater();
        var (caller, receiver) = (AddRadio(1, 0), AddRadio(2, 12));

        Wake(caller);

        Assert.Equal(RadioState.Receiving, receiver.Radio.State);
        Assert.Equal(new Reception(null), receiver.LastResult!.Reception);
        Assert.NotNull(repeater.Repeater.Slots[0].Call);
    }

    [Fact]
    public void A_radio_hears_the_repeater_from_far_away_but_does_not_reach_it()
    {
        AddRepeater(0);
        var (near, far) = (AddRadio(1), AddRadio(2, 40));

        Wake(near);
        Assert.True(far.LastResult!.Reception.IsHeard);
        near.StopTalking();
        far.Talk();

        Assert.Equal(TransmitBlock.NoRepeater, far.Radio.TransmitBlock);
        Assert.Equal(RepeaterMiss.OutOfRange, _lab.Lab.CheckRepeater(far)!.Miss);
    }

    [Fact]
    public void A_low_battery_already_shows_while_the_radio_wakes_the_repeater()
    {
        AddRepeater();
        var caller = AddRadio(1);
        caller.Radio.SetBattery(BatteryLevel.Low);

        caller.Talk();

        Assert.Equal((RadioState.WakingRepeater, LedState.TransmittingOnLowBattery), (caller.Radio.State, caller.Radio.Led!.State));
    }

    [Fact, Trait(Section, "2.4.1.1")]
    public void The_first_radio_wakes_the_repeater_and_the_next_one_talks_at_once()
    {
        var repeater = AddRepeater();
        var (caller, receiver) = (AddRadio(1), AddRadio(2));
        Assert.Equal(RepeaterState.Asleep, repeater.Repeater.State);

        caller.Talk();
        Assert.Equal(RadioState.WakingRepeater, caller.Radio.State);
        Assert.Equal(RadioState.Idle, receiver.Radio.State);
        _lab.Clock.Advance(Radio.RepeaterWakeTime);
        Assert.Equal(RadioState.Transmitting, caller.Radio.State);
        caller.StopTalking();
        receiver.Talk();

        Assert.Equal(RadioState.Transmitting, receiver.Radio.State);
    }

    [Fact, Trait(Section, "2.4.1.1")]
    public void The_repeater_sleeps_after_the_inactivity_timer()
    {
        var repeater = AddRepeater();
        var caller = AddRadio(1);
        Wake(caller);
        _lab.Clock.Advance(Settings.InactivityTimer * 2);
        Assert.Equal(RepeaterState.Awake, repeater.Repeater.State);

        caller.StopTalking();
        _lab.Clock.Advance(Settings.InactivityTimer - TimeSpan.FromMilliseconds(1));
        Assert.Equal(RepeaterState.Awake, repeater.Repeater.State);
        Assert.True(repeater.Repeater.Slots[0].IsTransmitting);
        _lab.Clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(RepeaterState.Asleep, repeater.Repeater.State);
        Assert.False(repeater.Repeater.Slots[0].IsTransmitting);
    }

    [Fact, Trait(Section, "2.46.1.47")]
    public void Two_calls_run_at_once_in_two_slots()
    {
        var repeater = AddRepeater();
        var (one, two) = (AddRadio(1), AddRadio(2));
        var (three, four) = (AddRadio(3, 0, (Slot, "2")), AddRadio(4, 0, (Slot, "2")));

        Wake(one);
        three.Talk();

        Assert.Equal(1, two.Radio.IncomingCall!.CallerId);
        Assert.Equal(3, four.Radio.IncomingCall!.CallerId);
        Assert.Equal(new Reception(MissReason.DifferentTimeSlot, 2, 1), _lab.Lab.LastCall!.Receptions[two]);
        Assert.All(repeater.Repeater.Slots, slot => Assert.True(slot.IsTransmitting));
    }

    [Fact]
    public void A_third_call_waits_for_a_free_slot()
    {
        AddRepeater();
        var (caller, third) = (AddRadio(1), AddRadio(3, 0, (Contact, "\"Group A\""), (Channel + ".rxGroupList", null)));
        Wake(caller);

        third.Talk();

        Assert.Equal(TransmitBlock.SlotBusy, third.Radio.TransmitBlock);
    }

    [Fact, Trait(Section, "2.4.1.18")]
    public void During_the_hang_time_only_the_same_group_can_talk()
    {
        AddRepeater();
        var (caller, member, stranger) = (AddRadio(1), AddRadio(2), AddRadio(3, 0, (Contact, "\"Group A\"")));
        Wake(caller);
        caller.StopTalking();

        // The stranger answers to its own group, because it doesn't listen to the other one.
        stranger.Talk();
        Assert.Equal(TransmitBlock.SlotBusy, stranger.Radio.TransmitBlock);
        stranger.StopTalking();
        member.Talk();
        Assert.Equal(RadioState.Transmitting, member.Radio.State);
        member.StopTalking();
        _lab.Clock.Advance(Settings.GroupCallHangTime);
        stranger.Talk();

        Assert.Equal(RadioState.Transmitting, stranger.Radio.State);
    }

    [Fact, Trait(Section, "2.4.1.19")]
    public void During_the_hang_time_of_a_private_call_only_the_two_radios_can_talk()
    {
        AddRepeater();
        var caller = AddRadio(1, 0, (Contact, "\"Student 2\""));
        var (called, other) = (AddRadio(2), AddRadio(3, 0, (Contact, "\"Student 2\"")));
        Wake(caller);
        caller.StopTalking();

        other.Talk();
        Assert.Equal(TransmitBlock.SlotBusy, other.Radio.TransmitBlock);
        called.Talk();

        Assert.Equal(RadioState.Transmitting, called.Radio.State);
        Assert.Equal(2, caller.Radio.IncomingCall!.CallerId);
    }

    [Fact, Trait(Section, "2.4.1.20")]
    public void An_alarm_goes_through_the_repeater_and_is_confirmed()
    {
        var repeater = AddRepeater();
        var (caller, receiver) = (AddRadio(1), AddRadio(2, 12));
        var tones = new List<RadioTone>();
        caller.Radio.ToneSounded += tones.Add;

        caller.Radio.Press(ControlKind.Emergency);
        _lab.Clock.Advance(TimeSpan.FromMilliseconds(100));
        caller.Radio.Release(ControlKind.Emergency);
        Assert.True(receiver.Radio.IncomingCall!.IsEmergency);
        _lab.Clock.Advance(Lab.AlarmTime);

        Assert.Equal(RadioTone.EmergencyAcknowledged, tones[^1]);
        Assert.True(repeater.Repeater.Slots[0].LastCall!.IsEmergency);
    }

    [Theory, Trait(Section, "2.46.1.8 and 2.46.1.22")]
    [InlineData("channel.rxFrequencyMhz", "447", RepeaterMiss.DifferentUplink, "446.025", "447")]
    [InlineData("channel.txFrequencyMhz", "457", RepeaterMiss.DifferentDownlink, "456.025", "457")]
    [InlineData("channel.colorCode", "2", RepeaterMiss.DifferentColorCode, "1", "2")]
    public void One_wrong_setting_gives_its_reason(string path, string value, RepeaterMiss miss, string radio, string repeater)
    {
        AddRepeater(3, (path, value));
        var caller = AddRadio(1);

        caller.Talk();

        Assert.Equal(TransmitBlock.NoRepeater, caller.Radio.TransmitBlock);
        var check = _lab.Lab.CheckRepeater(caller)!;
        Assert.Equal((miss, radio, repeater), (check.Miss, Text(check.RadioValue), Text(check.RepeaterValue)));

        static string? Text(object? value) => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void A_repeater_that_is_off_or_too_far_away_does_not_answer()
    {
        var caller = AddRadio(1);
        caller.Talk();
        Assert.Null(_lab.Lab.CheckRepeater(caller));
        caller.StopTalking();
        var repeater = AddRepeater(3, ("channel.power", "\"low\""));

        _lab.Lab.Move(repeater, new(13, 0));
        caller.Talk();
        Assert.Equal(TransmitBlock.NoRepeater, caller.Radio.TransmitBlock);
        Assert.Equal(RepeaterMiss.OutOfRange, _lab.Lab.CheckRepeater(caller)!.Miss);
        repeater.Repeater.Switch(false);

        Assert.Equal(RepeaterMiss.Off, _lab.Lab.CheckRepeater(caller)!.Miss);
    }

    [Fact]
    public void A_repeater_that_is_switched_off_ends_the_call_for_the_others()
    {
        var repeater = AddRepeater();
        var (caller, receiver) = (AddRadio(1), AddRadio(2, 12));
        Wake(caller);

        repeater.Repeater.Switch(false);

        Assert.Equal(RadioState.Idle, receiver.Radio.State);
        Assert.Null(repeater.Repeater.Slots[0].Call);
    }

    [Fact, Trait(Section, "2.46.1.22")]
    public void Talkaround_goes_past_the_repeater()
    {
        var repeater = AddRepeater();
        var talkaround = ("buttons.side1.shortPress", (string?)"\"repeaterTalkaround\"");
        var (caller, near, far) = (AddRadio(1, 0, talkaround), AddRadio(2, 1), AddRadio(3, 12));
        caller.Click(ControlKind.Side1);

        caller.Talk();

        Assert.Equal(RadioState.Receiving, near.Radio.State);
        Assert.Equal(MissReason.OutOfRange, far.LastResult!.Reception.Miss);
        Assert.Equal(RepeaterState.Asleep, repeater.Repeater.State);
    }

    [Fact]
    public void A_saved_repeater_opens_the_same()
    {
        var repeater = AddRepeater(4, ("channel.colorCode", "5"));
        repeater.Repeater.Switch(false);
        var json = LabFile.Of(_lab.Lab).ToJson();

        var other = new TestLab();
        other.Lab.Open(LabFile.Read(json).File!);

        Assert.Equal(json, LabFile.Of(other.Lab).ToJson());
        var opened = Assert.Single(other.Lab.Repeaters);
        Assert.Equal((5, RepeaterState.Off), (opened.Repeater.Configuration.ColorCode, opened.Repeater.State));
    }

    [Fact]
    public void New_settings_restart_the_repeater()
    {
        var repeater = AddRepeater();

        _lab.Lab.Program(repeater, Codeplug(("channel.colorCode", "3")));

        Assert.Equal((3, RepeaterState.StartingUp), (repeater.Repeater.Configuration.ColorCode, repeater.Repeater.State));
    }

    private static RepeaterCodeplug Codeplug(params (string Path, string Value)[] changes)
    {
        var (codeplug, problems) = RepeaterCodeplug.Read(
            changes.Aggregate(RepeaterCodeplug.Sample.Json, (json, change) => JsonEditor.Change(json, change.Path, change.Value)),
            RepeaterModel.Slr5500);
        Assert.Empty(problems);
        return codeplug!;
    }

    private LabRepeater AddRepeater(double kilometres = 3, params (string Path, string Value)[] changes)
    {
        var repeater = _lab.Lab.AddRepeater("Repeater", new(kilometres, 0), RepeaterModel.Slr5500, Codeplug(changes), isOn: true);
        _lab.Clock.Advance(Repeater.StartUpTime);
        return repeater;
    }

    private LabRadio AddRadio(int id, double kilometres = 0, params (string Path, string? Value)[] changes)
    {
        var radio = _lab.Add(id, kilometres, changes);
        radio.Radio.SelectZone(1);
        return radio;
    }

    private void Wake(LabRadio caller)
    {
        caller.Talk();
        _lab.Clock.Advance(Radio.RepeaterWakeTime);
        Assert.Equal(RadioState.Transmitting, caller.Radio.State);
    }
}
