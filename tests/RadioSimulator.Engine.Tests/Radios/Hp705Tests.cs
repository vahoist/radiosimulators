using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Programming;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Tests.Labs;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>What the HP705 does without a menu and a keypad. The section numbers are those of the HP70X user manual.</summary>
public class Hp705Tests
{
    private const string Sample = "hytera-hp705.json";

    private readonly TestRadio _test = new("HP705", Sample);

    /// <summary>2.1 and 2.2</summary>
    [Fact]
    public void It_has_a_display_but_no_menu_and_no_keypad()
    {
        var model = _test.Radio.Model;

        Assert.Equal((null, 0.91m), (model.Display!.Pixels, model.Display.DiagonalInches));
        Assert.Empty(model.Menu);
        Assert.Null(model.PasswordEntry);
        Assert.Equal(
            [ControlKind.SmartKnob, ControlKind.Ptt, ControlKind.Side1, ControlKind.Side2, ControlKind.Emergency, ControlKind.Power],
            model.Controls.Select(control => control.Kind));
    }

    /// <summary>4.1</summary>
    [Fact]
    public void The_on_off_key_is_held_for_on_and_for_off()
    {
        var radio = _test.Radio;

        Click(ControlKind.Power);
        Assert.Equal(RadioState.Off, radio.State);
        Hold(ControlKind.Power);
        Assert.Equal(RadioState.StartingUp, radio.State);
        _test.Clock.Advance(Radio.StartUpTime);

        Click(ControlKind.Power);
        Assert.Equal(RadioState.Idle, radio.State);
        Hold(ControlKind.Power);
        Assert.Equal(RadioState.Off, radio.State);
    }

    /// <summary>4.2 and 4.3.1</summary>
    [Fact]
    public void The_smart_knob_changes_the_volume_and_after_a_press_the_channel()
    {
        var radio = _test.Start();

        radio.TurnSmartKnob(1);
        Click(ControlKind.SmartKnob);
        radio.TurnSmartKnob(1);
        Assert.Equal((6, 2), (radio.Volume, radio.ChannelPosition));

        _test.Clock.Advance(Radio.SmartKnobTime);
        radio.TurnSmartKnob(-1);
        Assert.Equal((5, 2), (radio.Volume, radio.ChannelPosition));
    }

    /// <summary>4.3.1, 7.3, 7.4.1 and 7.9</summary>
    [Fact]
    public void The_programmable_keys_do_what_the_sample_says()
    {
        var radio = _test.Start();

        Click(ControlKind.Side1);
        Assert.True(radio.IsScanning);
        Assert.Equal(LedPattern.SlowBlinking, radio.Led!.Pattern);
        Click(ControlKind.Side1);
        Assert.False(radio.IsScanning);

        Hold(ControlKind.Side1);
        Assert.Equal(PowerLevel.Low, radio.PowerOf(radio.Channel!));

        Click(ControlKind.Side2);
        Assert.Equal(("Repeater", NoticeKind.ZoneSelected), (radio.Zone.Name, radio.Notice!.Kind));
        Hold(ControlKind.Side2);
        Assert.True(radio.IsTalkaround(radio.Channel!));
    }

    /// <summary>7.13</summary>
    [Fact]
    public void Tk_starts_an_emergency_and_a_hold_ends_it()
    {
        var radio = _test.Start();
        radio.Press(ControlKind.Emergency);
        _test.Clock.Advance(radio.Configuration.Buttons.EmergencyShortPress);
        radio.Release(ControlKind.Emergency);
        Assert.Equal((RadioState.SendingEmergency, LedColor.Orange, LedPattern.FastBlinking), (radio.State, radio.Led!.Color, radio.Led.Pattern));

        Hold(ControlKind.Emergency);
        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact]
    public void It_talks_with_an_hp785()
    {
        var lab = new TestLab();
        var hp705 = lab.Add("HP705", Sample, 9);
        var hp785 = lab.Add("HP785", "hytera-hp785.json", 6, kilometres: 1);

        hp705.Talk();
        Assert.Equal((RadioState.Receiving, 9), (hp785.Radio.State, hp785.Radio.IncomingCall!.CallerId));
        hp705.StopTalking();
        hp785.Talk();
        Assert.Equal((RadioState.Receiving, 6), (hp705.Radio.State, hp705.Radio.IncomingCall!.CallerId));
    }

    /// <summary>2.2</summary>
    [Fact]
    public void The_programming_form_has_only_its_keys()
    {
        var model = _test.Radio.Model;
        var form = SettingsForm.Of(model);
        var labels = form.SetOf("buttons").Fields
            .Where(field => field.Kind == SettingsKind.ButtonFunction && field.IsFor(model) && field.Path.EndsWith(".shortPress", StringComparison.Ordinal))
            .Select(field => field.LabelFor(model));

        Assert.Equal(["TK Short Press", "SK1 Short Press", "SK2 Short Press"], labels);
        Assert.True(form.SetOf("menu").NeedsMenu);
    }

    private void Click(ControlKind control)
    {
        _test.Radio.Press(control);
        _test.Radio.Release(control);
    }

    private void Hold(ControlKind control)
    {
        _test.Radio.Press(control);
        _test.Clock.Advance(_test.Radio.Configuration.Buttons.LongPress);
        _test.Radio.Release(control);
    }
}
