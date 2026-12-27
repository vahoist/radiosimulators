using RadioSimulator.Engine.Air;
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

    private LabRadio Add(int id, double kilometres = 0, params (string, string?)[] changes) =>
        _lab.Add("PT580H Plus", "hytera-pt580h-plus.json", id, kilometres, changes);
}
