using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>The manual names are explained in <see cref="RadioTests"/> and <see cref="ButtonTests"/>.</summary>
public class SignalTests
{
    private const string Section = "Section";

    /// <summary>The LED table of the plan, from Guide 5.3.1 and the Ex guide, p. 12.</summary>
    [Theory, Trait(Section, "Guide 5.3.1; Ex guide, LED Indicator, p. 12; CPS 2.6.2.1")]
    [InlineData(LedState.PoweringUp, LedColor.Green, LedPattern.Solid)]
    [InlineData(LedState.Transmitting, LedColor.Green, LedPattern.Solid)]
    [InlineData(LedState.SendingAlertOrEmergency, LedColor.Green, LedPattern.Solid)]
    [InlineData(LedState.BatteryHigh, LedColor.Green, LedPattern.Solid)]
    [InlineData(LedState.ReceivingCall, LedColor.Green, LedPattern.Blinking)]
    [InlineData(LedState.ChannelActivity, LedColor.Green, LedPattern.Blinking)]
    [InlineData(LedState.ReceivingEncryptedCall, LedColor.Green, LedPattern.DoubleBlinking)]
    [InlineData(LedState.Monitoring, LedColor.Yellow, LedPattern.Solid)]
    [InlineData(LedState.BatteryFair, LedColor.Yellow, LedPattern.Solid)]
    [InlineData(LedState.BluetoothDiscoverable, LedColor.Yellow, LedPattern.Solid)]
    [InlineData(LedState.Scanning, LedColor.Yellow, LedPattern.Blinking)]
    [InlineData(LedState.CallAlertUnanswered, LedColor.Yellow, LedPattern.Blinking)]
    [InlineData(LedState.SearchingSite, LedColor.Yellow, LedPattern.DoubleBlinking)]
    [InlineData(LedState.GroupCallAlertUnanswered, LedColor.Yellow, LedPattern.DoubleBlinking)]
    [InlineData(LedState.Locked, LedColor.Yellow, LedPattern.DoubleBlinking)]
    [InlineData(LedState.SelfTestFailed, LedColor.Red, LedPattern.Blinking)]
    [InlineData(LedState.ReceivingEmergency, LedColor.Red, LedPattern.Blinking)]
    [InlineData(LedState.TransmittingOnLowBattery, LedColor.Red, LedPattern.Blinking)]
    [InlineData(LedState.OutOfRange, LedColor.Red, LedPattern.Blinking)]
    [InlineData(LedState.MuteMode, LedColor.Red, LedPattern.Blinking)]
    [InlineData(LedState.BatteryLow, LedColor.Red, LedPattern.Blinking)]
    public void The_dp4400e_shows_each_row_of_the_led_table(LedState state, LedColor color, LedPattern pattern)
    {
        var rule = TestRadio.ModelOf("DP4400e").LedFor(state)!;

        Assert.Equal((color, pattern), (rule.Color, rule.Pattern));
    }

    public static TheoryData<LedState?, Action<Radio>> LedCases => new()
    {
        { null, _ => { } },
        { LedState.Transmitting, radio => radio.Press(ControlKind.Ptt) },
        { LedState.ReceivingCall, radio => radio.StartReceiving(new(CallType.Group, 2)) },
        { LedState.ReceivingEncryptedCall, radio => radio.StartReceiving(new(CallType.Group, 2, IsEncrypted: true)) },
        { LedState.ReceivingEmergency, radio => radio.StartReceiving(new(CallType.Group, 2, IsEmergency: true)) },
        { LedState.ChannelActivity, radio => radio.SetChannelActivity(ChannelActivity.Other) },
        { LedState.TransmittingOnLowBattery, radio => { radio.SetBattery(BatteryLevel.Low); radio.Press(ControlKind.Ptt); } },
        { LedState.Monitoring, radio => Click(radio, ControlKind.Side1) },
        { LedState.Scanning, radio => Click(radio, ControlKind.Side3) },
        { LedState.BatteryHigh, radio => Click(radio, ControlKind.Side2) },
        { LedState.BatteryFair, radio => { radio.SetBattery(BatteryLevel.Fair); Click(radio, ControlKind.Side2); } },
        { LedState.BatteryLow, radio => { radio.SetBattery(BatteryLevel.Low); Click(radio, ControlKind.Side2); } },
    };

    [Theory]
    [MemberData(nameof(LedCases))]
    public void The_led_follows_what_the_radio_does(LedState? expected, Action<Radio> act)
    {
        var radio = TestRadio.Started(("buttons.side2.shortPress", "\"batteryIndicator\""));

        act(radio);

        Assert.Equal(expected, radio.Led?.State);
    }

    [Fact, Trait(Section, "Guide 2.8")]
    public void The_start_shows_green_and_ends_with_a_tone()
    {
        var test = new TestRadio();
        var tones = Record(test.Radio);
        Assert.Null(test.Radio.Led);

        test.Radio.TurnVolumeKnob(1);
        Assert.Equal(LedState.PoweringUp, test.Radio.Led!.State);
        Assert.Empty(tones);

        test.Clock.Advance(Radio.StartUpTime);
        Assert.Equal([RadioTone.PowerUp], tones);
    }

    [Theory, Trait(Section, "CPS 2.4.11.8")]
    [InlineData("none", false, false)]
    [InlineData("analog", true, false)]
    [InlineData("digital", false, true)]
    [InlineData("analogAndDigital", true, true)]
    public void The_talk_permit_tone_depends_on_the_channel_type(string setting, bool onAnalogue, bool onDigital)
    {
        var radio = TestRadio.Started(("general.talkPermitTone", $"\"{setting}\""));
        var tones = Record(radio);

        Click(radio, ControlKind.Ptt);
        Assert.Equal(onDigital, tones.Contains(RadioTone.TalkPermit));

        tones.Clear();
        radio.TurnChannelKnob(TestRadio.AnalogueChannel);
        Click(radio, ControlKind.Ptt);
        Assert.Equal(onAnalogue, tones.Contains(RadioTone.TalkPermit));
    }

    [Fact, Trait(Section, "Ex guide, p. 9")]
    public void A_refused_ptt_sounds_until_it_is_released()
    {
        var radio = TestRadio.Started();
        radio.TurnChannelKnob(9);

        radio.Press(ControlKind.Ptt);
        Assert.Equal(RadioTone.TalkProhibit, radio.ContinuousTone);

        radio.Release(ControlKind.Ptt);
        Assert.Null(radio.ContinuousTone);
    }

    [Fact]
    public void The_time_out_also_tells_the_user_to_release_ptt()
    {
        var test = new TestRadio();
        var radio = test.Start();
        radio.Press(ControlKind.Ptt);

        test.Clock.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(RadioTone.TalkProhibit, radio.ContinuousTone);

        radio.Release(ControlKind.Ptt);
        Assert.Null(radio.ContinuousTone);
    }

    [Fact, Trait(Section, "Guide 5.7.22.1")]
    public void The_password_has_its_own_tones()
    {
        var radio = TestRadio.Started(("general.password", "\"1111\""));
        var tones = Record(radio);
        Assert.Equal(RadioTone.PasswordPrompt, radio.ContinuousTone);

        Click(radio, ControlKind.Side1);
        Assert.Null(radio.ContinuousTone);
        Assert.Equal([RadioTone.Positive], tones);

        Click(radio, ControlKind.Side1);
        Click(radio, ControlKind.Side2);
        Assert.Equal(RadioTone.PasswordPrompt, radio.ContinuousTone);
    }

    [Fact, Trait(Section, "Guide 5.7.22.1")]
    public void The_power_up_tone_waits_for_the_correct_password()
    {
        var test = new TestRadio(("general.password", "\"1111\""));
        var tones = Record(test.Radio);
        var radio = test.Start();
        Assert.Empty(tones);

        for (var press = 0; press < 3; press++)
        {
            Click(radio, ControlKind.Side1);
        }

        Assert.Equal(RadioTone.PowerUp, tones[^1]);
        Assert.Single(tones, RadioTone.PowerUp);
    }

    [Fact, Trait(Section, "Guide 5.7.22")]
    public void A_locked_radio_blinks_yellow_twice_after_a_tone()
    {
        var radio = TestRadio.Started(("general.password", "\"1111\""));
        var tones = Record(radio);

        for (var press = 0; press < 9; press++)
        {
            Click(radio, ControlKind.Side3);
        }

        Assert.Equal(LedState.Locked, radio.Led!.State);
        Assert.Equal(RadioTone.Alert, tones[^1]);
    }

    [Theory, Trait(Section, "Ex guide, Emergency Operation, p. 29")]
    [InlineData(true, RadioTone.EmergencyAcknowledged)]
    [InlineData(false, RadioTone.Negative)]
    public void A_tone_tells_whether_somebody_received_the_emergency(bool acknowledged, RadioTone expected)
    {
        var test = new TestRadio();
        var radio = test.Start();
        var tones = Record(radio);
        radio.Press(ControlKind.Emergency);
        test.Clock.Advance(TimeSpan.FromMilliseconds(100));
        radio.Release(ControlKind.Emergency);
        Assert.Equal(LedState.SendingAlertOrEmergency, radio.Led!.State);

        if (acknowledged)
        {
            radio.AcknowledgeEmergency();
        }
        test.Clock.Advance(Radio.EmergencyRetryTime);

        Assert.Equal([expected], tones);
    }

    [Fact, Trait(Section, "CPS 2.4.11.1")]
    public void With_the_tones_off_only_a_received_emergency_sounds()
    {
        var test = new TestRadio(("general.allTones", "false"));
        var tones = Record(test.Radio);
        var radio = test.Start();
        Click(radio, ControlKind.Ptt);
        Click(radio, ControlKind.Side3);
        radio.TurnChannelKnob(9);
        radio.Press(ControlKind.Ptt);
        Assert.Null(radio.ContinuousTone);
        Assert.Empty(tones);

        radio.StartReceiving(new(CallType.Group, 2, IsEmergency: true));

        Assert.Equal([RadioTone.EmergencyReceived], tones);
    }

    [Theory]
    [InlineData("DP4400e", RadioTone.Key)]
    [InlineData("DP4800e")]
    [InlineData("R7")]
    [InlineData("R7a", RadioTone.Key)]
    [InlineData("HP785")]
    [InlineData("HM785")]
    [InlineData("PD505", RadioTone.Key, RadioTone.PasswordPrompt)]
    [InlineData("PT580H Plus")]
    public void A_model_has_no_tones_for_parts_that_it_does_not_have(string model, params RadioTone[] missing)
    {
        Assert.Equal(missing.Order(), Enum.GetValues<RadioTone>().Except(Radio.TonesOf(TestRadio.ModelOf(model))).Order());
    }

    private static List<RadioTone> Record(Radio radio)
    {
        var tones = new List<RadioTone>();
        radio.ToneSounded += tones.Add;
        return tones;
    }

    private static void Click(Radio radio, ControlKind control)
    {
        radio.Press(control);
        radio.Release(control);
    }
}
