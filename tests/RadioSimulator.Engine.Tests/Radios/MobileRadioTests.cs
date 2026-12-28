using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>What only the DM4600e does. The section numbers are those of the DM4000/DM4000e user guide.</summary>
public class MobileRadioTests
{
    private readonly TestRadio _test = new("DM4600e", "student-4-mobile.json");

    /// <summary>4.1 and 4.2</summary>
    [Fact]
    public void The_power_button_switches_on_at_once_and_off_after_a_hold()
    {
        var radio = _test.Radio;

        radio.Press(ControlKind.Power);
        Assert.Equal(RadioState.StartingUp, radio.State);
        _test.Clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(RadioState.Idle, radio.State);
        radio.Release(ControlKind.Power);

        Click(ControlKind.Power);
        Assert.Equal(RadioState.Idle, radio.State);

        radio.Press(ControlKind.Power);
        _test.Clock.Advance(radio.Configuration.Buttons.LongPress);
        Assert.Equal(RadioState.Off, radio.State);
    }

    [Fact]
    public void A_press_of_the_power_button_leaves_the_menu_open()
    {
        var radio = _test.Start();
        radio.OpenMenu();

        Click(ControlKind.Power);

        Assert.Equal(RadioState.Menu, radio.State);
    }

    /// <summary>9.3</summary>
    [Fact]
    public void After_a_hold_the_knob_offers_channels_and_a_press_selects_one()
    {
        var radio = _test.Start();

        radio.TurnSmartKnob(1);
        Click(ControlKind.SmartKnob);
        radio.TurnSmartKnob(1);
        Assert.Equal((7, 1), (radio.Volume, radio.ChannelPosition));

        HoldKnob();
        Assert.Equal(1, radio.OfferedPosition);
        radio.TurnSmartKnob(1);
        radio.TurnSmartKnob(1);
        Assert.Equal((7, 1, 3), (radio.Volume, radio.ChannelPosition, radio.OfferedPosition));

        Click(ControlKind.SmartKnob);
        Assert.Equal((3, null, false), (radio.ChannelPosition, radio.OfferedPosition, radio.IsSmartKnobOnChannels));
    }

    [Fact]
    public void Turning_a_pressed_knob_selects_nothing()
    {
        var radio = _test.Start();
        HoldKnob();

        radio.Press(ControlKind.SmartKnob);
        radio.TurnSmartKnob(1);
        radio.Release(ControlKind.SmartKnob);

        Assert.Equal((1, 2), (radio.ChannelPosition, radio.OfferedPosition));
    }

    [Fact]
    public void Up_and_menu_ok_also_choose_the_offered_channel_and_back_keeps_the_old_one()
    {
        var radio = _test.Start();

        HoldKnob();
        Type(RadioKey.Up, RadioKey.Up, RadioKey.Down, RadioKey.MenuOk);
        Assert.Equal((RadioState.Idle, 2, null), (radio.State, radio.ChannelPosition, radio.OfferedPosition));

        HoldKnob();
        Type(RadioKey.Up, RadioKey.Back);
        Assert.Equal((2, null), (radio.ChannelPosition, radio.OfferedPosition));
    }

    [Fact]
    public void The_offered_channel_disappears_after_the_menu_time_and_during_a_transmission()
    {
        var radio = _test.Start();

        HoldKnob();
        _test.Clock.Advance(radio.Configuration.Menu.HangTime!.Value);
        Assert.Null(radio.OfferedPosition);

        HoldKnob();
        radio.TurnSmartKnob(1);
        radio.Press(ControlKind.Ptt);
        Assert.Equal((RadioState.Transmitting, 1, null), (radio.State, radio.ChannelPosition, radio.OfferedPosition));
    }

    [Fact]
    public void Another_zone_takes_the_offered_channel_away()
    {
        var radio = _test.Start();
        HoldKnob();
        radio.TurnSmartKnob(-1);

        radio.SelectZone(1);

        Assert.Null(radio.OfferedPosition);
        Assert.True(radio.ChannelPosition <= radio.KnobPositions);
    }

    /// <summary>Table 6</summary>
    [Fact]
    public void Up_and_down_change_the_channel_on_the_home_screen()
    {
        var radio = _test.Start();

        Type(RadioKey.Up);
        Assert.Equal(2, radio.ChannelPosition);
        Type(RadioKey.Down, RadioKey.Down);
        Assert.Equal(radio.Zone.Channels.Count, radio.ChannelPosition);
    }

    [Fact]
    public void P3_and_p4_do_what_is_programmed()
    {
        var radio = _test.Start();

        Click(ControlKind.P3);
        Assert.True(radio.IsScanning);
        radio.Press(ControlKind.P4);
        _test.Clock.Advance(radio.Configuration.Buttons.EmergencyShortPress);
        radio.Release(ControlKind.P4);
        Assert.Equal(RadioState.SendingEmergency, radio.State);
    }

    private void Click(ControlKind control)
    {
        _test.Radio.Press(control);
        _test.Radio.Release(control);
    }

    private void HoldKnob()
    {
        _test.Radio.Press(ControlKind.SmartKnob);
        _test.Clock.Advance(_test.Radio.Configuration.Buttons.LongPress);
        _test.Radio.Release(ControlKind.SmartKnob);
    }

    private void Type(params RadioKey[] keys)
    {
        foreach (var key in keys)
        {
            _test.Radio.PressKey(key);
            _test.Radio.ReleaseKey(key);
        }
    }
}
