using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Tests.Labs;

namespace RadioSimulator.Engine.Tests.Radios;

public class HyteraTests
{
    private readonly TestRadio _hp785 = new("HP785", "hytera-hp785.json");

    [Fact]
    public void The_light_of_the_hp785_follows_a_call()
    {
        Hold(_hp785, ControlKind.P2);
        AssertLight(LedColor.Green, LedPattern.Blinking);
        _hp785.Clock.Advance(Radio.StartUpTime);
        Assert.Null(_hp785.Radio.Led);

        _hp785.Radio.Press(ControlKind.Ptt);
        AssertLight(LedColor.Red, LedPattern.Solid);
        _hp785.Radio.Release(ControlKind.Ptt);
        AssertLight(LedColor.Orange, LedPattern.Solid);
        _hp785.Clock.Advance(_hp785.Radio.Configuration.General.GroupCallHangTime);
        Assert.Null(_hp785.Radio.Led);

        _hp785.Radio.StartReceiving(new(CallType.Group, 2, GroupId: 100));
        AssertLight(LedColor.Green, LedPattern.Solid);
    }

    [Fact]
    public void The_hp785_switches_on_and_off_with_a_long_press_of_its_power_key()
    {
        var hp785 = new TestRadio("HP785", "hytera-hp785.json");
        var radio = hp785.Radio;

        Click(radio, ControlKind.P2);
        Assert.Equal(RadioState.Off, radio.State);
        Hold(hp785, ControlKind.P2);
        Assert.Equal(RadioState.StartingUp, radio.State);
        hp785.Clock.Advance(Radio.StartUpTime);
        Assert.Equal(RadioState.Idle, radio.State);

        radio.TurnVolumeKnob(0);
        Assert.Equal(RadioState.Idle, radio.State);
        Hold(hp785, ControlKind.P2);
        Assert.Equal(RadioState.Off, radio.State);
    }

    [Fact]
    public void The_smart_knob_changes_channels_for_five_seconds_after_a_press()
    {
        var hp785 = new TestRadio("HP785", "hytera-hp785.json");
        var radio = hp785.Start();

        radio.TurnSmartKnob(1);
        Assert.Equal((6, 1), (radio.Volume, radio.ChannelPosition));

        Click(radio, ControlKind.SmartKnob);
        radio.TurnSmartKnob(-1);
        Assert.Equal((6, 5), (radio.Volume, radio.ChannelPosition));
        radio.TurnSmartKnob(1);
        Assert.Equal(1, radio.ChannelPosition);

        hp785.Clock.Advance(Radio.SmartKnobTime);
        radio.TurnSmartKnob(-1);
        Assert.Equal((5, 1), (radio.Volume, radio.ChannelPosition));
    }

    [Fact]
    public void The_pressed_smart_knob_goes_out_with_a_second_press_or_after_five_seconds()
    {
        var hp785 = new TestRadio("HP785", "hytera-hp785.json");
        var radio = hp785.Radio;
        Click(radio, ControlKind.SmartKnob);
        Assert.False(radio.IsSmartKnobPressed);

        hp785.Start();
        Click(radio, ControlKind.SmartKnob);
        Assert.True(radio.IsSmartKnobPressed);
        Click(radio, ControlKind.SmartKnob);
        Assert.False(radio.IsSmartKnobPressed);
        radio.TurnSmartKnob(1);
        Assert.Equal((6, 1), (radio.Volume, radio.ChannelPosition));

        Click(radio, ControlKind.SmartKnob);
        hp785.Clock.Advance(Radio.SmartKnobTime);
        Assert.False(radio.IsSmartKnobPressed);
    }

    [Fact]
    public void The_smart_knob_turns_past_the_loudest_volume_and_while_the_radio_is_off()
    {
        var radio = new TestRadio("HP785", "hytera-hp785.json").Start();

        for (var click = 0; click < Radio.MaxVolume; click++)
        {
            radio.TurnSmartKnob(1);
        }
        Assert.Equal((Radio.MaxVolume, Radio.MaxVolume), (radio.Volume, radio.SmartKnobClicks));

        var off = new Radio(radio.Model, radio.Configuration, TimeProvider.System);
        var changes = 0;
        off.Changed += () => changes++;
        off.TurnSmartKnob(-1);
        Assert.Equal((RadioState.Off, 5, -1, 1), (off.State, off.Volume, off.SmartKnobClicks, changes));
    }

    [Fact]
    public void Up_and_down_work_on_the_home_screen_and_in_the_menu()
    {
        var radio = new TestRadio("HP785", "hytera-hp785.json").Start();

        Type(radio, RadioKey.Up);
        Assert.Equal(2, radio.ChannelPosition);
        Type(radio, RadioKey.Down);
        Assert.Equal(1, radio.ChannelPosition);

        Type(radio, RadioKey.MenuOk, RadioKey.Down);
        Assert.Equal((1, 1), (radio.ChannelPosition, radio.Menu!.SelectedIndex));
        Click(radio, ControlKind.P2);
        Assert.Null(radio.Menu);
    }

    [Fact]
    public void The_zone_menu_of_the_hp785_opens_the_channels_of_a_zone()
    {
        var radio = new TestRadio("HP785", "hytera-hp785.json").Start();

        Type(radio, RadioKey.MenuOk, RadioKey.Down, RadioKey.MenuOk, RadioKey.Down, RadioKey.MenuOk);
        Assert.Equal([MenuOption.SetDefault, "Class RPT", "Listen only"], radio.Menu!.Rows.Select(row => row.Label));

        Type(radio, RadioKey.Down, RadioKey.Down, RadioKey.MenuOk);
        Assert.Equal(("Repeater", "Listen only"), (radio.Zone.Name, radio.Channel!.Name));
    }

    [Fact]
    public void Only_new_settings_unlock_the_hp785_after_wrong_passwords()
    {
        var hp785 = new TestRadio("HP785", "hytera-hp785.json", ("general.password", "\"1234\""));
        var radio = hp785.Start();
        for (var digit = 0; digit < 12; digit++)
        {
            Type(radio, RadioKey.Digit5);
        }

        hp785.Clock.Advance(Radio.LockTime * 2);
        Assert.Equal(RadioState.Locked, radio.State);
        Hold(hp785, ControlKind.P2);
        Hold(hp785, ControlKind.P2);
        hp785.Clock.Advance(Radio.StartUpTime);
        Assert.Equal(RadioState.Locked, radio.State);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_saved_lab_keeps_the_power_of_a_radio_with_a_power_key(bool isOn)
    {
        var lab = new TestLab();
        var radio = lab.Lab.AddNewRadio("Radio {0}", TestLab.ModelOf("HP785"));
        radio.Radio.TurnVolumeKnob(0);
        if (!isOn)
        {
            radio.Radio.Press(ControlKind.P2);
            lab.Clock.Advance(radio.Radio.Configuration.Buttons.LongPress);
        }

        var other = new TestLab();
        other.Lab.Open(LabFile.Read(LabFile.Of(lab.Lab).ToJson()).File!);

        Assert.Equal((isOn, 0), (other.Lab.Radios[0].Radio.State != RadioState.Off, other.Lab.Radios[0].Radio.Volume));
    }

    [Fact]
    public void A_hp785_and_a_motorola_radio_talk_to_each_other()
    {
        var lab = new TestLab();
        var motorola = lab.Add(1);
        var hytera = lab.Add("HP785", "hytera-hp785.json", 5, kilometres: 1);

        motorola.Talk();
        Assert.Equal(RadioState.Receiving, hytera.Radio.State);
        motorola.StopTalking();
        hytera.Talk();
        Assert.Equal(RadioState.Receiving, motorola.Radio.State);
    }

    private static void Hold(TestRadio radio, ControlKind control)
    {
        radio.Radio.Press(control);
        radio.Clock.Advance(radio.Radio.Configuration.Buttons.LongPress);
        radio.Radio.Release(control);
    }

    private static void Type(Radio radio, params RadioKey[] keys)
    {
        foreach (var key in keys)
        {
            radio.PressKey(key);
            radio.ReleaseKey(key);
        }
    }

    private static void Click(Radio radio, ControlKind control)
    {
        radio.Press(control);
        radio.Release(control);
    }

    private void AssertLight(LedColor color, LedPattern pattern) =>
        Assert.Equal((color, pattern), (_hp785.Radio.Led!.Color, _hp785.Radio.Led.Pattern));
}
