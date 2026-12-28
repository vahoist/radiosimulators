using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>What the programming window says before the settings are written.</summary>
public class ExpectTests
{
    private const string First = TestLab.FirstChannel;

    private readonly TestLab _lab = new();

    [Fact]
    public void Every_radio_counts_with_its_best_channel()
    {
        var (caller, other) = (_lab.Add(1), _lab.Add(2));
        other.Radio.TurnChannelKnob(3);

        var result = Assert.Single(_lab.Lab.Expect(caller, caller.Codeplug, 0, TestLab.AnaloguePosition - 1));

        Assert.Equal((other, "Analogue"), (result.Radio, result.Channel.Name));
        Assert.True(result.Reception.IsHeard);
    }

    [Fact]
    public void Wrong_settings_give_the_same_reason_as_a_real_call()
    {
        var (caller, other) = (_lab.Add(1), _lab.Add(2));
        var codeplug = TestLab.Codeplug("DP4400e", "student-1.json", (First + ".colorCode", "7"));

        var expected = Assert.Single(_lab.Lab.Expect(caller, codeplug, 0, 0)).Reception;
        _lab.Lab.Program(caller, codeplug);
        _lab.Clock.Advance(Radio.StartUpTime);
        caller.Talk();

        Assert.Equal(new(MissReason.DifferentColorCode, 7, 1), expected);
        Assert.Equal(expected, other.LastResult!.Reception);
    }

    [Fact]
    public void A_repeater_channel_needs_its_repeater()
    {
        var (caller, other) = (_lab.Add(1), _lab.Add(2, 12));
        var channel = caller.Radio.Configuration.Zones[1].Channels[0];
        Assert.Empty(_lab.Lab.Expect(caller, caller.Codeplug, 1, 0));
        Assert.Null(_lab.Lab.ExpectRepeater(caller, caller.Radio.Configuration, channel));

        var repeater = _lab.Lab.AddRepeater("Repeater", new(3, 0), RepeaterModel.Slr5500, RepeaterCodeplug.Sample, isOn: true);
        Assert.Equal(RepeaterMiss.Off, _lab.Lab.ExpectRepeater(caller, caller.Radio.Configuration, channel)!.Miss);
        _lab.Clock.Advance(Repeater.StartUpTime);

        Assert.Null(_lab.Lab.ExpectRepeater(caller, caller.Radio.Configuration, channel)!.Miss);
        var result = Assert.Single(_lab.Lab.Expect(caller, caller.Codeplug, 1, 0));
        Assert.Equal((other, true), (result.Radio, result.Reception.IsHeard));
        Assert.All(repeater.Repeater.Slots, slot => Assert.Null(slot.Call));
    }

    [Fact]
    public void A_receive_only_channel_starts_no_call()
    {
        var caller = _lab.Add(1);
        _lab.Add(2);

        Assert.Empty(_lab.Lab.Expect(caller, caller.Codeplug, 1, 1));
    }
}
