using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Tests.Labs;

namespace RadioSimulator.Engine.Tests.Radios;

public class HyteraTests
{
    private readonly TestRadio _pd505 = new("PD505", "hytera-pd505.json");

    [Fact]
    public void The_light_of_the_pd505_follows_a_call()
    {
        _pd505.Radio.SwitchOn(5);
        AssertLight(LedColor.Green, LedPattern.Blinking);
        _pd505.Clock.Advance(Radio.StartUpTime);
        Assert.Null(_pd505.Radio.Led);

        _pd505.Radio.Press(ControlKind.Ptt);
        AssertLight(LedColor.Red, LedPattern.Solid);
        _pd505.Radio.Release(ControlKind.Ptt);
        AssertLight(LedColor.Orange, LedPattern.Solid);
        _pd505.Clock.Advance(_pd505.Radio.Configuration.General.GroupCallHangTime);
        Assert.Null(_pd505.Radio.Led);

        _pd505.Radio.StartReceiving(new(CallType.Group, 2, GroupId: 100));
        AssertLight(LedColor.Green, LedPattern.Solid);
    }

    [Theory]
    [InlineData(BatteryLevel.High, false)]
    [InlineData(BatteryLevel.Low, true)]
    public void The_pd505_shows_a_usual_light_for_what_its_manual_does_not_list(BatteryLevel battery, bool isEncrypted)
    {
        var radio = _pd505.Start();
        radio.SetBattery(battery);
        radio.Press(ControlKind.Ptt);
        AssertLight(LedColor.Red, LedPattern.Solid);
        radio.Release(ControlKind.Ptt);

        radio.StartReceiving(new(CallType.Group, 2, isEncrypted, GroupId: 100));
        AssertLight(LedColor.Green, LedPattern.Solid);
    }

    [Fact]
    public void Sk1_goes_through_the_zones()
    {
        var radio = _pd505.Start();

        Click(radio, ControlKind.Side1);
        Assert.Equal("Repeater", radio.Zone.Name);
        Click(radio, ControlKind.Side1);
        Assert.Equal("Direct", radio.Zone.Name);
    }

    [Fact]
    public void A_pd505_and_a_motorola_radio_talk_to_each_other()
    {
        var lab = new TestLab();
        var motorola = lab.Add(1);
        var hytera = lab.Add("PD505", "hytera-pd505.json", 5, kilometres: 1);

        motorola.Talk();
        Assert.Equal(RadioState.Receiving, hytera.Radio.State);
        motorola.StopTalking();
        hytera.Talk();
        Assert.Equal(RadioState.Receiving, motorola.Radio.State);
    }

    private static void Click(Radio radio, ControlKind control)
    {
        radio.Press(control);
        radio.Release(control);
    }

    private void AssertLight(LedColor color, LedPattern pattern) =>
        Assert.Equal((color, pattern), (_pd505.Radio.Led!.Color, _pd505.Radio.Led.Pattern));
}
