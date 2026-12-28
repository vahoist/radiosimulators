using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>What the map of the lab shows: the zones, the way of a call, and who receives it.</summary>
public class MapTests
{
    private readonly TestLab _lab = new();

    [Fact]
    public void A_direct_call_goes_from_the_caller_to_each_radio()
    {
        var (caller, near, far) = (_lab.Add(1), _lab.Add(2, 1), _lab.Add(3, 7));

        caller.Talk();

        var call = Assert.Single(_lab.Lab.ShownCalls);
        Assert.Empty(call.Relays);
        Assert.Equal(new CallArrival(new(null), caller, IsInRange: true), call.Arrivals[near]);
        Assert.Equal(new CallArrival(new(MissReason.OutOfRange), caller, IsInRange: false), call.Arrivals[far]);
    }

    [Fact]
    public void A_call_through_a_repeater_shows_who_is_outside_its_zone_or_has_other_settings()
    {
        var repeater = AddRepeater(3);
        var caller = AddOnRepeater(1);
        var inside = AddOnRepeater(2, 12);
        var outside = AddOnRepeater(3, 54);
        var otherSlot = AddOnRepeater(4, 6, (TestLab.RepeaterChannel + ".timeSlot", "2"));
        var otherChannel = _lab.Add(5, 1);

        caller.Talk();
        _lab.Clock.Advance(Radio.RepeaterWakeTime);

        var call = Assert.Single(_lab.Lab.ShownCalls);
        Assert.True(call.NeedsRelay);
        Assert.Equal(new CallRelay(caller, repeater), Assert.Single(call.Relays));
        Assert.Equal(new CallArrival(new(null), repeater, IsInRange: true), call.Arrivals[inside]);
        Assert.Equal(new CallArrival(new(MissReason.OutOfRange), repeater, IsInRange: false), call.Arrivals[outside]);
        Assert.Equal((MissReason.DifferentTimeSlot, true), (call.Arrivals[otherSlot].Reception.Miss, call.Arrivals[otherSlot].IsInRange));
        // Its frequency is the one that the caller sends on, but it isn't on the channel of the repeater.
        Assert.Equal((MissReason.DifferentFrequency, true), (call.Arrivals[otherChannel].Reception.Miss, call.Arrivals[otherChannel].IsInRange));
    }

    [Fact]
    public void A_radio_that_leaves_the_zone_during_a_call_is_a_miss_on_the_map()
    {
        var (caller, receiver) = (_lab.Add(1), _lab.Add(2, 1));
        caller.Talk();

        _lab.Lab.Move(receiver, new(9, 0));

        var call = Assert.Single(_lab.Lab.ShownCalls);
        Assert.Equal(MissReason.OutOfRange, call.Arrivals[receiver].Reception.Miss);
        Assert.True(call.Receptions[receiver].IsHeard);
    }

    [Fact]
    public void A_caller_that_leaves_the_repeater_loses_its_way()
    {
        AddRepeater(3);
        var (caller, receiver) = (AddOnRepeater(1), AddOnRepeater(2));
        caller.Talk();
        _lab.Clock.Advance(Radio.RepeaterWakeTime);

        _lab.Lab.Move(caller, new(18, 0));

        var call = Assert.Single(_lab.Lab.ShownCalls);
        Assert.Empty(call.Relays);
        Assert.Equal(MissReason.NotRelayed, call.Arrivals[receiver].Reception.Miss);
    }

    [Fact]
    public void The_result_of_a_call_stays_until_the_lab_changes()
    {
        var (caller, receiver) = (_lab.Add(1), _lab.Add(2, 1));
        caller.Talk();
        caller.StopTalking();
        Assert.Single(_lab.Lab.ShownCalls);

        _lab.Lab.Move(receiver, new(9, 0));
        Assert.Empty(_lab.Lab.ShownCalls);
        // Going back doesn't bring the old result back.
        _lab.Lab.Move(receiver, new(1, 0));
        Assert.Empty(_lab.Lab.ShownCalls);
    }

    [Fact]
    public void Another_channel_or_a_refused_call_hides_the_result()
    {
        var (caller, receiver) = (_lab.Add(1), _lab.Add(2, 1));
        caller.Talk();
        caller.StopTalking();
        receiver.Radio.TurnChannelKnob(2);
        Assert.Empty(_lab.Lab.ShownCalls);

        caller.Talk();
        caller.StopTalking();
        Assert.Single(_lab.Lab.ShownCalls);
        caller.Radio.SelectZone(1);
        caller.Talk();

        Assert.Equal(TransmitBlock.NoRepeater, caller.Radio.TransmitBlock);
        Assert.Empty(_lab.Lab.ShownCalls);
    }

    [Fact]
    public void A_repeater_has_a_zone_only_while_it_works()
    {
        var repeater = AddRepeater(3);
        Assert.Equal(50, Lab.RangeOf(repeater));

        repeater.Repeater.Switch(false);

        Assert.Null(Lab.RangeOf(repeater));
    }

    [Fact]
    public void The_zone_of_a_channel_is_that_of_its_repeater()
    {
        var radio = AddOnRepeater(1);
        Assert.Null(_lab.Lab.RelayOf(radio));

        var repeater = AddRepeater(3);
        Assert.Equal(repeater, _lab.Lab.RelayOf(radio));
        _lab.Lab.Move(radio, new(20, 0));
        Assert.Equal(repeater, _lab.Lab.RelayOf(radio));
        radio.Radio.SelectZone(0);

        Assert.Null(_lab.Lab.RelayOf(radio));
    }

    private LabRepeater AddRepeater(double kilometres)
    {
        var repeater = _lab.Lab.AddRepeater("Repeater", new(kilometres, 0), RepeaterModel.Slr5500, RepeaterCodeplug.Sample, isOn: true);
        _lab.Clock.Advance(Repeater.StartUpTime);
        return repeater;
    }

    private LabRadio AddOnRepeater(int id, double kilometres = 0, params (string Path, string? Value)[] changes)
    {
        var radio = _lab.Add(id, kilometres, changes);
        radio.Radio.SelectZone(1);
        return radio;
    }
}
