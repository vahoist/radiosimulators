using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>"Ex guide" is the DP4401 Ex user guide. The other names are explained in <see cref="RadioTests"/>.</summary>
public class ButtonTests
{
    private const string Section = "Section";
    private const int RepeaterZone = 1;

    [Fact, Trait(Section, "CPS 2.6.2")]
    public void Changing_the_function_in_the_configuration_changes_what_the_button_does()
    {
        var zones = new ButtonTest("zoneToggle");
        zones.Click();
        Assert.Equal("Repeater", zones.Radio.Zone.Name);

        var power = new ButtonTest("highLowPower");
        power.Click();
        Assert.Equal("Direct", power.Radio.Zone.Name);
        Assert.Equal(PowerLevel.Low, power.Radio.PowerOf(power.Radio.Channel!));
    }

    [Theory, Trait(Section, "CPS 2.6.1.3")]
    [InlineData(1000)]
    [InlineData(3750)]
    public void The_configured_time_separates_a_short_press_from_a_long_one(int longPress)
    {
        var test = new ButtonTest("zoneToggle", "highLowPower", ("buttons.longPressMs", $"{longPress}"));

        test.Hold(longPress - 1);
        Assert.Equal("Repeater", test.Radio.Zone.Name);
        Assert.Equal([RadioTone.Positive], test.Tones);

        test.Radio.Press(ControlKind.Side1);
        test.Clock.Advance(TimeSpan.FromMilliseconds(longPress));
        Assert.Equal(PowerLevel.Low, test.Radio.PowerOf(test.Radio.Channel!));
        test.Radio.Release(ControlKind.Side1);
        Assert.Equal("Repeater", test.Radio.Zone.Name);
    }

    [Fact, Trait(Section, "Guide 5.5.1")]
    public void Zone_toggle_switches_between_two_zones_with_different_tones()
    {
        var test = new ButtonTest("zoneToggle");

        test.Click();
        test.Click();

        Assert.Equal("Direct", test.Radio.Zone.Name);
        Assert.Equal([RadioTone.Positive, RadioTone.Negative], test.Tones);
    }

    [Fact, Trait(Section, "Guide 5.5.1 and 5.8.8")]
    public void The_tone_of_a_zone_change_comes_before_the_announcement()
    {
        var test = new ButtonTest("zoneToggle");
        var tonesBeforeAnnouncement = 0;
        test.Radio.Announced += _ => tonesBeforeAnnouncement = test.Tones.Count;

        test.Click();

        Assert.Equal(1, tonesBeforeAnnouncement);
    }

    [Fact, Trait(Section, "Guide 5.8.6")]
    public void Power_is_low_after_a_positive_tone_and_belongs_to_the_channel()
    {
        var test = new ButtonTest("highLowPower");
        test.Click();
        Assert.Equal([RadioTone.Positive], test.Tones);

        test.Radio.Press(ControlKind.Ptt);
        Assert.Equal(PowerLevel.Low, test.Radio.Transmission!.Power);
        test.Radio.Release(ControlKind.Ptt);

        test.Radio.TurnChannelKnob(3);
        Assert.Equal(PowerLevel.High, test.Radio.PowerOf(test.Radio.Channel!));
    }

    [Fact, Trait(Section, "Ex guide, Talkaround, p. 22; CPS 2.46.1.22")]
    public void Talkaround_transmits_on_the_receive_frequency_and_stays_after_power_off()
    {
        var test = new ButtonTest("repeaterTalkaround");
        test.Radio.SelectZone(RepeaterZone);
        test.Click();
        Assert.Equal([RadioTone.Positive], test.Tones);

        test.Radio.TurnVolumeKnob(0);
        test.Start();
        test.Radio.Press(ControlKind.Ptt);
        Assert.Equal(456.025m, test.Radio.Transmission!.FrequencyMhz);
        test.Radio.Release(ControlKind.Ptt);

        test.Click();
        test.Radio.Press(ControlKind.Ptt);
        Assert.Equal(446.025m, test.Radio.Transmission!.FrequencyMhz);
        Assert.Equal([RadioTone.Positive, RadioTone.PowerUp, RadioTone.TalkPermit, RadioTone.Negative, RadioTone.TalkPermit], test.Tones);
    }

    [Fact, Trait(Section, "CPS 2.46.1.22")]
    public void Talkaround_is_refused_on_a_channel_that_does_not_allow_it()
    {
        var test = new ButtonTest("repeaterTalkaround");

        test.Click();

        Assert.False(test.Radio.IsTalkaround(test.Radio.Channel!));
        Assert.Equal([RadioTone.Negative], test.Tones);
    }

    [Fact, Trait(Section, "Ex guide, Scan, pp. 25–26")]
    public void Scan_starts_with_a_positive_tone_and_pauses_during_a_transmission()
    {
        var test = new ButtonTest("scan");
        test.Click();
        Assert.True(test.Radio.IsScanning);

        test.Radio.Press(ControlKind.Ptt);
        Assert.False(test.Radio.IsScanning);
        test.Radio.Release(ControlKind.Ptt);
        Assert.False(test.Radio.IsScanning);
        test.Clock.Advance(test.Radio.Configuration.General.GroupCallHangTime);
        Assert.True(test.Radio.IsScanning);

        test.Click();
        Assert.False(test.Radio.IsScanning);
        Assert.Equal([RadioTone.Positive, RadioTone.TalkPermit, RadioTone.Negative], test.Tones);
    }

    [Fact]
    public void Scan_is_refused_on_a_channel_without_a_scan_list()
    {
        var test = new ButtonTest("scan");
        test.Radio.TurnChannelKnob(2);

        test.Click();

        Assert.False(test.Radio.IsScanning);
        Assert.Equal([RadioTone.Negative], test.Tones);
    }

    [Fact, Trait(Section, "Ex guide, Monitoring a Channel, p. 23")]
    public void Monitor_on_a_long_press_lasts_while_the_button_is_held()
    {
        var test = new ButtonTest("unassigned", "monitor");

        test.Radio.Press(ControlKind.Side1);
        test.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.True(test.Radio.IsMonitoring);

        test.Radio.Release(ControlKind.Side1);
        Assert.False(test.Radio.IsMonitoring);
    }

    [Fact, Trait(Section, "CPS 2.6.2.1")]
    public void Monitor_on_a_short_press_is_switched_on_and_off()
    {
        var test = new ButtonTest("monitor");

        test.Click();
        Assert.True(test.Radio.IsMonitoring);

        test.Click();
        Assert.False(test.Radio.IsMonitoring);
    }

    [Fact, Trait(Section, "CPS 2.6.2.1")]
    public void Monitor_needs_the_admit_criteria_always()
    {
        var test = new ButtonTest("monitor", "unassigned", ("zones[0].channels[0].admitCriteria", "\"channelFree\""));

        test.Click();

        Assert.False(test.Radio.IsMonitoring);
    }

    [Fact, Trait(Section, "Ex guide, Squelch, p. 37; CPS 2.46.1.14")]
    public void Squelch_changes_only_on_an_analogue_channel()
    {
        var test = new ButtonTest("tightNormalSquelch");
        test.Click();
        test.Radio.TurnChannelKnob(TestRadio.AnalogueChannel);
        test.Click();

        Assert.Equal(Squelch.Tight, test.Radio.SquelchOf(test.Radio.Channel!));
        Assert.Equal([RadioTone.Negative, RadioTone.Positive], test.Tones);
    }

    [Fact, Trait(Section, "Guide 5.8.5")]
    public void The_tones_can_be_switched_off_and_on()
    {
        var test = new ButtonTest("allAlertTones", "zoneToggle");
        test.Click();
        test.Hold(2000);
        Assert.Equal([RadioTone.Negative], test.Tones);

        test.Click();
        Assert.Equal([RadioTone.Negative, RadioTone.Positive], test.Tones);
    }

    [Fact, Trait(Section, "CPS 2.6.2.1, Battery Indicator")]
    public void The_battery_level_is_shown_for_a_short_time()
    {
        var test = new ButtonTest("batteryIndicator");
        test.Click();
        Assert.True(test.Radio.IsShowingBattery);

        test.Clock.Advance(Radio.BatteryCheckTime);
        Assert.False(test.Radio.IsShowingBattery);
    }

    [Fact, Trait(Section, "Guide 5.8.8")]
    public void The_radio_announces_a_selected_channel_until_announcements_are_switched_off()
    {
        var test = new ButtonTest("voiceAnnouncement", "channelAnnouncement");
        test.Radio.TurnChannelKnob(2);
        test.Radio.TurnChannelKnob(9);
        test.Click();
        test.Radio.TurnChannelKnob(3);
        Assert.Equal(["Direct 2 Group A", "Direct 9 "], test.Announcements);

        test.Hold(2000);
        Assert.Equal("Direct 3 Everyone", test.Announcements[^1]);
    }

    [Theory, Trait(Section, "CPS 2.6.1.2")]
    [InlineData(299, RadioState.Idle)]
    [InlineData(300, RadioState.SendingEmergency)]
    public void An_emergency_needs_its_own_press_time(int milliseconds, RadioState state)
    {
        var test = new ButtonTest("emergencyOn", "emergencyOff", ("buttons.emergencyShortPressMs", "300"));

        test.Hold(milliseconds);

        Assert.Equal(state, test.Radio.State);
    }

    [Fact, Trait(Section, "Ex guide, Emergency Operation, pp. 28–32")]
    public void An_emergency_ends_when_it_is_acknowledged_switched_off_or_unanswered()
    {
        var test = new ButtonTest("emergencyOn", "emergencyOff");

        test.Hold(100);
        test.Radio.AcknowledgeEmergency();
        Assert.Equal(RadioState.Idle, test.Radio.State);

        test.Hold(100);
        test.Hold(2000);
        Assert.Equal(RadioState.Idle, test.Radio.State);

        test.Hold(100);
        Assert.Equal(RadioState.SendingEmergency, test.Radio.State);
        test.Clock.Advance(Radio.EmergencyRetryTime);
        Assert.Equal(RadioState.Idle, test.Radio.State);
    }

    [Fact, Trait(Section, "CPS 2.46.3.39")]
    public void An_emergency_does_not_wait_for_a_free_channel()
    {
        var test = new ButtonTest("emergencyOn", "unassigned", ("zones[0].channels[0].admitCriteria", "\"channelFree\""));
        test.Radio.StartReceiving(new(CallType.Private, 2));

        test.Hold(100);

        Assert.Equal(RadioState.SendingEmergency, test.Radio.State);
    }

    [Fact]
    public void Switching_the_radio_off_forgets_a_button_that_is_held()
    {
        var test = new ButtonTest("unassigned", "zoneToggle");
        test.Radio.Press(ControlKind.Side1);
        test.Radio.TurnVolumeKnob(0);
        test.Start();

        test.Clock.Advance(TimeSpan.FromSeconds(5));
        test.Radio.Release(ControlKind.Side1);

        Assert.Equal("Direct", test.Radio.Zone.Name);
    }

    [Fact]
    public void Every_function_of_the_format_works()
    {
        foreach (var function in Enum.GetValues<ButtonFunction>())
        {
            new ButtonTest(System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(function.ToString())).Click();
        }
    }

    /// <summary>A started radio with two functions on side button 1.</summary>
    private sealed class ButtonTest
    {
        private readonly TestRadio _test;

        public ButtonTest(string shortPress, string longPress = "unassigned", params (string, string?)[] changes)
        {
            _test = new TestRadio([
                ("buttons.side1", $$"""{ "shortPress": "{{shortPress}}", "longPress": "{{longPress}}" }"""), .. changes]);
            Start();
            Radio.ToneSounded += Tones.Add;
            Radio.Announced += announcement => Announcements.Add(
                $"{announcement.Zone.Name} {announcement.ChannelPosition} {announcement.Channel?.Name}");
        }

        public Radio Radio => _test.Radio;

        public Microsoft.Extensions.Time.Testing.FakeTimeProvider Clock => _test.Clock;

        public List<RadioTone> Tones { get; } = [];

        public List<string> Announcements { get; } = [];

        public void Start() => _test.Start();

        public void Click() => Hold(100);

        public void Hold(int milliseconds)
        {
            Radio.Press(ControlKind.Side1);
            Clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
            Radio.Release(ControlKind.Side1);
        }
    }
}
