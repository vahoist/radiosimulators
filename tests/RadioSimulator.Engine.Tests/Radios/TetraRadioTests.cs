using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Radios;

public class TetraRadioTests
{
    private const string Sample = "hytera-pt580h-plus.json";

    private readonly TestRadio _test = new("PT580H Plus", Sample);

    private Radio Radio => _test.Radio;

    /// <summary>F4 owner's manual, pp. 8–9</summary>
    [Fact]
    public void An_arrow_key_does_what_is_programmed_until_a_menu_is_open()
    {
        var radio = new TestRadio("PT580H Plus", "hytera-pt580h-plus.json", ("buttons.left", """{ "shortPress": "contacts" }""")).Start();

        radio.PressKey(RadioKey.Left);
        radio.ReleaseKey(RadioKey.Left);
        Assert.Equal(MenuItem.Contacts, radio.Menu!.Title);

        radio.PressKey(RadioKey.Left);
        radio.ReleaseKey(RadioKey.Left);
        Assert.Equal(MenuItem.Contacts, radio.Menu!.Title);
    }

    [Fact]
    public void The_light_follows_dmo()
    {
        _test.Start();
        AssertLight(LedState.DirectModeFree, LedColor.Green, LedPattern.SlowBlinking);

        Radio.SetChannelActivity(ChannelActivity.SameColorCode);
        AssertLight(LedState.ChannelActivity, LedColor.Orange, LedPattern.Solid);
        Radio.Press(ControlKind.Ptt);
        Assert.Equal(TransmitBlock.ChannelBusy, Radio.TransmitBlock);
        Radio.Release(ControlKind.Ptt);

        Radio.SetChannelActivity(ChannelActivity.None);
        Radio.SetBattery(BatteryLevel.Low);
        AssertLight(LedState.BatteryWarning, LedColor.Red, LedPattern.SlowBlinking);
        Radio.Press(ControlKind.Ptt);
        AssertLight(LedState.Transmitting, LedColor.Red, LedPattern.Solid);
    }

    [Fact]
    public void The_menu_changes_between_dmo_and_tmo()
    {
        _test.Start();

        Type(RadioKey.MenuOk, RadioKey.Down, RadioKey.Down, RadioKey.Down, RadioKey.MenuOk);
        Assert.Equal([(TetraMode.Tmo, false), (TetraMode.Dmo, true)], Radio.Menu!.Rows.Select(row => ((TetraMode)row.Label, row.IsChecked)));
        Type(RadioKey.MenuOk);

        Assert.Equal((RadioState.Idle, "Network", "Class"), (Radio.State, Radio.Zone.Name, Radio.Channel!.Name));
        Assert.Null(Radio.Led);
    }

    [Fact]
    public void In_tmo_the_light_does_not_show_a_busy_channel()
    {
        _test.Start();
        Click(ControlKind.Side1);

        Radio.SetChannelActivity(ChannelActivity.SameColorCode);

        Assert.Null(Radio.Led);
    }

    [Fact]
    public void A_key_changes_the_mode()
    {
        _test.Start();

        Click(ControlKind.Side1);
        Assert.Equal("Network", Radio.Zone.Name);
        Click(ControlKind.Side1);
        Assert.Equal("Direct", Radio.Zone.Name);
    }

    [Fact]
    public void In_tmo_the_radio_needs_a_base_station()
    {
        _test.Start();
        Click(ControlKind.Side1);
        Radio.Press(ControlKind.Ptt);
        Assert.Equal((RadioState.Transmitting, "Class"), (Radio.State, Radio.Transmission!.Contact!.Name));
        Radio.Release(ControlKind.Ptt);

        Radio.SetNetwork(false);
        AssertLight(LedState.OutOfService, LedColor.Orange, LedPattern.SlowBlinking);
        Radio.Press(ControlKind.Ptt);
        Assert.Equal(TransmitBlock.NoNetwork, Radio.TransmitBlock);
        Radio.Release(ControlKind.Ptt);
        Radio.Press(ControlKind.Emergency);
        _test.Clock.Advance(TimeSpan.FromSeconds(0.6));
        Radio.Release(ControlKind.Emergency);
        Assert.Equal(RadioState.Idle, Radio.State);

        Click(ControlKind.Side1);
        Radio.Press(ControlKind.Ptt);
        Assert.Equal(RadioState.Transmitting, Radio.State);
    }

    [Fact]
    public void A_group_for_listening_shows_that_talking_is_prohibited()
    {
        _test.Start();
        Click(ControlKind.Side1);
        Radio.TurnChannelKnob(3);

        AssertLight(LedState.TransmitProhibited, LedColor.Orange, LedPattern.Solid);
    }

    [Fact]
    public void A_typed_number_or_a_name_in_the_phonebook_makes_an_individual_call()
    {
        _test.Start();
        Type(RadioKey.Digit2);
        Radio.Press(ControlKind.Ptt);
        Assert.Equal(new Contact("Student 2", CallType.Private, 2), Radio.Transmission!.Contact);
        Assert.Equal("", Radio.DialedNumber);
        Radio.Release(ControlKind.Ptt);

        _test.Clock.Advance(TimeSpan.FromSeconds(10));
        Type(RadioKey.MenuOk, RadioKey.MenuOk);
        Assert.Equal(["Student 1", "Student 2"], Radio.Menu!.Rows.Select(row => row.Label));
        Radio.Press(ControlKind.Ptt);
        Assert.Equal("Student 1", Radio.Transmission!.Contact!.Name);
    }

    [Fact]
    public void The_end_key_clears_the_number_closes_the_menu_and_stops_an_emergency()
    {
        _test.Start();
        Type(RadioKey.Digit2, RadioKey.End);
        Assert.Equal("", Radio.DialedNumber);

        Type(RadioKey.MenuOk, RadioKey.MenuOk, RadioKey.End);
        Assert.Null(Radio.Menu);

        Radio.Press(ControlKind.Emergency);
        _test.Clock.Advance(TimeSpan.FromSeconds(0.6));
        Radio.Release(ControlKind.Emergency);
        Assert.Equal(RadioState.SendingEmergency, Radio.State);
        Type(RadioKey.End);
        Assert.Equal(RadioState.Idle, Radio.State);
    }

    [Fact]
    public void After_three_wrong_pins_the_puk_allows_a_new_pin()
    {
        var test = new TestRadio("PT580H Plus", Sample, ("general.password", "\"1234\""));
        var radio = test.Start();
        TypeDigits(radio, "111122223333");
        Assert.Equal(RadioState.EnteringPuk, radio.State);

        // Switching off doesn't help.
        radio.TurnVolumeKnob(0);
        test.Start();
        Assert.Equal(RadioState.EnteringPuk, radio.State);

        TypeDigits(radio, "00000000");
        Assert.Equal((RadioState.EnteringPuk, NoticeKind.WrongPuk), (radio.State, radio.Notice!.Kind));
        TypeDigits(radio, "12345678");
        Assert.Equal(RadioState.ChoosingPassword, radio.State);
        TypeDigits(radio, "4321");
        Assert.Equal(RadioState.Idle, radio.State);

        radio.TurnVolumeKnob(0);
        test.Start();
        TypeDigits(radio, "4321");
        Assert.Equal(RadioState.Idle, radio.State);
    }

    private void AssertLight(LedState state, LedColor color, LedPattern pattern) =>
        Assert.Equal((state, color, pattern), (Radio.Led!.State, Radio.Led.Color, Radio.Led.Pattern));

    private void Type(params RadioKey[] keys)
    {
        foreach (var key in keys)
        {
            Radio.PressKey(key);
            Radio.ReleaseKey(key);
        }
    }

    private static void TypeDigits(Radio radio, string digits)
    {
        foreach (var digit in digits)
        {
            radio.PressKey((RadioKey)(digit - '0'));
            radio.ReleaseKey((RadioKey)(digit - '0'));
        }
    }

    private void Click(ControlKind control)
    {
        Radio.Press(control);
        Radio.Release(control);
    }
}
