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
    public void After_a_call_a_receiver_that_moves_gets_a_new_result()
    {
        var (caller, receiver) = (_lab.Add(1), _lab.Add(2, 1));
        caller.Talk();
        caller.StopTalking();
        var call = Assert.Single(_lab.Lab.ShownCalls);
        Assert.False(call.IsRecalculated);

        _lab.Lab.Move(receiver, new(9, 0));
        Assert.Equal((call, new CallArrival(new(MissReason.OutOfRange), caller, IsInRange: false)), _lab.Lab.ResultOf(receiver));
        Assert.True(call.IsRecalculated);

        _lab.Lab.Move(receiver, new(2, 0));
        Assert.Equal((call, new CallArrival(new(null), caller, IsInRange: true)), _lab.Lab.ResultOf(receiver));
    }

    [Fact]
    public void After_a_call_a_caller_that_moves_changes_the_result_of_every_radio()
    {
        var (caller, first, second) = (_lab.Add(1), _lab.Add(2, 1), _lab.Add(3, 7));
        caller.Talk();
        caller.StopTalking();

        _lab.Lab.Move(caller, new(7, 0));

        Assert.Equal((MissReason.OutOfRange, null), (MissOf(first), MissOf(second)));
        // What the radios really did with the call stays the same.
        var call = _lab.Lab.LastCall!;
        Assert.Equal((null, MissReason.OutOfRange), (call.Receptions[first].Miss, call.Receptions[second].Miss));
        Assert.True(first.LastResult!.Reception.IsHeard);
    }

    [Fact]
    public void After_a_call_both_parts_of_the_way_through_a_repeater_are_recalculated()
    {
        var repeater = AddRepeater(3);
        var (caller, receiver) = (AddOnRepeater(1), AddOnRepeater(2, 40));
        caller.Talk();
        _lab.Clock.Advance(Radio.RepeaterWakeTime);
        caller.StopTalking();
        Assert.Null(MissOf(receiver));

        // The receiver is outside the zone now.
        _lab.Lab.Move(repeater, new(-3, 0));
        _lab.Lab.Move(receiver, new(50, 0));
        Assert.Equal((MissReason.OutOfRange, 1), (MissOf(receiver), _lab.Lab.LastCall!.Relays.Count));

        // The caller doesn't reach the repeater.
        _lab.Lab.Move(repeater, new(30, 0));
        Assert.Equal((MissReason.NotRelayed, 0), (MissOf(receiver), _lab.Lab.LastCall.Relays.Count));

        _lab.Lab.Move(caller, new(28, 0));
        Assert.Null(MissOf(receiver));
        Assert.Equal(new CallRelay(caller, repeater), Assert.Single(_lab.Lab.LastCall.Relays));

        repeater.Repeater.Switch(false);
        Assert.Equal(MissReason.NotRelayed, MissOf(receiver));
    }

    [Fact]
    public void A_repeater_that_moves_away_during_a_call_ends_the_reception()
    {
        var repeater = AddRepeater(3);
        var (caller, receiver) = (AddOnRepeater(1), AddOnRepeater(2));
        caller.Talk();
        _lab.Clock.Advance(Radio.RepeaterWakeTime);
        Assert.Null(MissOf(receiver));

        _lab.Lab.Move(repeater, new(30, 0));
        Assert.Equal(MissReason.NotRelayed, MissOf(receiver));

        _lab.Lab.Move(repeater, new(3, 0));
        Assert.Null(MissOf(receiver));
    }

    [Fact]
    public void Another_channel_of_a_receiver_and_a_new_radio_count_after_a_call_too()
    {
        var (caller, receiver) = (_lab.Add(1), _lab.Add(2, 1));
        caller.Talk();
        caller.StopTalking();

        receiver.Radio.TurnChannelKnob(2);
        var added = _lab.Add(3, 2);

        Assert.Equal((MissReason.DifferentFrequency, null), (MissOf(receiver), MissOf(added)));
        receiver.Radio.TurnVolumeKnob(0);
        Assert.Equal(MissReason.RadioOff, MissOf(receiver));
    }

    [Fact]
    public void Another_channel_of_the_caller_or_a_refused_call_hides_the_result()
    {
        var (caller, receiver) = (_lab.Add(1), _lab.Add(2, 1));
        caller.Talk();
        caller.StopTalking();
        caller.Radio.TurnChannelKnob(2);
        Assert.Empty(_lab.Lab.ShownCalls);
        Assert.Null(_lab.Lab.ResultOf(receiver));
        // Going back doesn't bring the old result back.
        caller.Radio.TurnChannelKnob(1);
        Assert.Empty(_lab.Lab.ShownCalls);

        caller.Talk();
        caller.StopTalking();
        Assert.Single(_lab.Lab.ShownCalls);
        receiver.Radio.SelectZone(1);
        Assert.Single(_lab.Lab.ShownCalls);
        receiver.Talk();

        Assert.Equal(TransmitBlock.NoRepeater, receiver.Radio.TransmitBlock);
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

    private MissReason? MissOf(LabRadio radio) => _lab.Lab.ResultOf(radio)!.Value.Arrival.Reception.Miss;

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
