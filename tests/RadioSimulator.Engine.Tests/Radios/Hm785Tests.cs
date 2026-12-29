using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Programming;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Tests.Labs;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>What the HM785 does differently from the HP785. The section numbers are those of the HM78X user manual.</summary>
public class Hm785Tests
{
    private const string Sample = "hytera-hm785.json";

    private readonly TestRadio _test = new("HM785", Sample);

    /// <summary>4.1</summary>
    [Fact]
    public void The_on_off_key_switches_on_after_a_hold_and_off_at_once()
    {
        var radio = _test.Radio;

        Click(ControlKind.Power);
        Assert.Equal(RadioState.Off, radio.State);

        radio.Press(ControlKind.Power);
        _test.Clock.Advance(radio.Configuration.Buttons.LongPress);
        Assert.Equal(RadioState.StartingUp, radio.State);
        _test.Clock.Advance(Radio.StartUpTime + radio.Configuration.Buttons.LongPress);
        radio.Release(ControlKind.Power);
        Assert.Equal(RadioState.Idle, radio.State);

        radio.Press(ControlKind.Power);
        Assert.Equal(RadioState.Off, radio.State);
        _test.Clock.Advance(radio.Configuration.Buttons.LongPress);
        Assert.Equal(RadioState.Off, radio.State);
    }

    /// <summary>4.3.1.3</summary>
    [Fact]
    public void The_smart_knob_changes_channels_after_a_press()
    {
        var radio = _test.Start();

        radio.TurnSmartKnob(1);
        Click(ControlKind.SmartKnob);
        radio.TurnSmartKnob(1);

        Assert.Equal((6, 2), (radio.Volume, radio.ChannelPosition));
    }

    /// <summary>2.1.1 and 2.2</summary>
    [Fact]
    public void The_end_key_closes_the_menu_and_otherwise_does_what_is_programmed()
    {
        var radio = _test.Start();
        radio.TurnChannelKnob(5);

        radio.OpenMenu();
        Click(ControlKind.P6);
        Assert.Equal((RadioState.Idle, Squelch.Normal), (radio.State, radio.SquelchOf(radio.Channel!)));

        Click(ControlKind.P6);
        Assert.Equal(Squelch.Tight, radio.SquelchOf(radio.Channel!));
    }

    [Fact]
    public void The_programmable_keys_do_what_the_sample_says()
    {
        var radio = _test.Start();

        Click(ControlKind.P4);
        Assert.Equal(2, radio.ChannelPosition);
        Click(ControlKind.P3);
        Assert.Equal(1, radio.ChannelPosition);
        Click(ControlKind.P2);
        Assert.Equal("Repeater", radio.Zone.Name);
        Click(ControlKind.P2);
        Click(ControlKind.P1);
        Assert.True(radio.IsScanning);
        Click(ControlKind.P5);
        Assert.Equal(MenuItem.Contacts, radio.Menu!.Title);
    }

    /// <summary>2.2: the navigation key isn't programmable.</summary>
    [Fact]
    public void Up_does_nothing_on_the_home_screen()
    {
        var radio = _test.Start();

        Type(RadioKey.Up);

        Assert.Equal((RadioState.Idle, 1), (radio.State, radio.ChannelPosition));
    }

    /// <summary>8.15.3</summary>
    [Fact]
    public void Only_emergency_off_or_the_power_key_ends_an_emergency()
    {
        var radio = _test.Start();
        radio.Press(ControlKind.Emergency);
        _test.Clock.Advance(radio.Configuration.Buttons.EmergencyShortPress);
        radio.Release(ControlKind.Emergency);
        Assert.Equal((LedColor.Orange, LedPattern.FastBlinking), (radio.Led!.Color, radio.Led.Pattern));

        Type(RadioKey.End);
        Click(ControlKind.P6);
        Assert.Equal(RadioState.SendingEmergency, radio.State);

        radio.Press(ControlKind.Emergency);
        _test.Clock.Advance(radio.Configuration.Buttons.LongPress);
        Assert.Equal(RadioState.Idle, radio.State);
    }

    /// <summary>The vehicle radio has more power, so a portable hears it but can't always answer.</summary>
    [Fact]
    public void It_reaches_a_portable_that_is_too_far_away_to_answer()
    {
        var lab = new TestLab();
        var mobile = lab.Add("HM785", Sample, 8);
        var portable = lab.Add("HP785", "hytera-hp785.json", 6, kilometres: 20);

        mobile.Talk();
        Assert.Equal(RadioState.Receiving, portable.Radio.State);
        mobile.StopTalking();
        portable.Talk();
        Assert.Equal(RadioState.Idle, mobile.Radio.State);
    }

    [Fact]
    public void It_shows_no_battery()
    {
        Assert.Equal(["HM785"], RadioModels.All.Where(model => !model.ShowsBattery).Select(model => model.Name));
    }

    /// <summary>2.2: the form uses the names of the manual.</summary>
    [Fact]
    public void The_programming_form_has_its_keys()
    {
        var labels = SettingsForm.Of(_test.Radio.Model).SetOf("buttons").Fields
            .Where(field => field.Kind == SettingsKind.ButtonFunction && field.IsFor(_test.Radio.Model) && field.Path.EndsWith(".shortPress", StringComparison.Ordinal))
            .Select(field => field.LabelFor(_test.Radio.Model));

        Assert.Equal(
            ["TK Short Press", "P1 Short Press", "P2 Short Press", "P3 Short Press", "P4 Short Press", "P5/Answer Short Press", "P6/End Short Press"], labels);
    }

    private void Click(ControlKind control)
    {
        _test.Radio.Press(control);
        _test.Radio.Release(control);
    }

    private void Type(RadioKey key)
    {
        _test.Radio.PressKey(key);
        _test.Radio.ReleaseKey(key);
    }
}
