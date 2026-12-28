using Microsoft.Extensions.Time.Testing;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>
/// Each test names the manual section that it checks. "CPS" is the CPS 2.0 Online Help, MN006055A01-AB.
/// "Guide" is the DP4400e user guide, 68012007022-GP.
/// </summary>
public class RadioTests
{
    private const string FirstChannel = "zones[0].channels[0]";
    private const string Section = "Section";

    private static readonly IncomingCall GroupCall = new(CallType.Group, 2);
    private static readonly IncomingCall PrivateCall = new(CallType.Private, 2);

    [Fact, Trait(Section, "Guide 2.8")]
    public void The_volume_knob_switches_the_radio_on_and_off()
    {
        var test = new TestRadio();
        Assert.Equal(RadioState.Off, test.Radio.State);

        test.Radio.TurnVolumeKnob(1);
        Assert.Equal(RadioState.StartingUp, test.Radio.State);

        test.Clock.Advance(Radio.StartUpTime);
        Assert.Equal(RadioState.Idle, test.Radio.State);

        test.Radio.TurnVolumeKnob(0);
        Assert.Equal(RadioState.Off, test.Radio.State);
    }

    [Fact, Trait(Section, "Guide 2.8")]
    public void Switching_off_during_the_start_cancels_it()
    {
        var test = new TestRadio();
        test.Radio.TurnVolumeKnob(1);
        test.Radio.TurnVolumeKnob(0);

        test.Clock.Advance(Radio.StartUpTime);

        Assert.Equal(RadioState.Off, test.Radio.State);
    }

    [Fact, Trait(Section, "Guide 2.10")]
    public void Changing_the_volume_does_not_restart_the_radio()
    {
        var radio = TestRadio.Started();

        radio.TurnVolumeKnob(8);

        Assert.Equal((8, RadioState.Idle), (radio.Volume, radio.State));
    }

    [Fact, Trait(Section, "Guide 5.5")]
    public void The_knob_selects_a_channel_of_the_zone()
    {
        var radio = TestRadio.Started();

        radio.TurnChannelKnob(2);
        Assert.Equal("Group A", radio.Channel!.Name);

        radio.SelectZone(1);
        Assert.Equal("Listen only", radio.Channel!.Name);
    }

    [Fact]
    public void Without_a_display_the_channel_knob_stops_at_both_ends()
    {
        var radio = TestRadio.Started();

        radio.TurnChannelKnobBy(-1);
        Assert.Equal((1, 0), (radio.ChannelPosition, radio.ChannelKnobClicks));

        radio.TurnChannelKnobBy(2);
        Assert.Equal((3, 2), (radio.ChannelPosition, radio.ChannelKnobClicks));

        radio.TurnChannelKnobBy(1000);
        Assert.Equal((radio.KnobPositions, radio.KnobPositions - 1), (radio.ChannelPosition, radio.ChannelKnobClicks));
    }

    [Fact]
    public void With_a_display_the_first_channel_comes_after_the_last_one()
    {
        var radio = new TestRadio("DP4800e", "student-1.json").Start();

        radio.TurnChannelKnobBy(-1);
        Assert.Equal((radio.KnobPositions, -1), (radio.ChannelPosition, radio.ChannelKnobClicks));

        radio.TurnChannelKnobBy(radio.KnobPositions + 1);
        Assert.Equal((1, radio.KnobPositions), (radio.ChannelPosition, radio.ChannelKnobClicks));
    }

    [Fact, Trait(Section, "Guide 5.5")]
    public void The_knob_position_counts_even_when_the_radio_is_off()
    {
        var test = new TestRadio();
        test.Radio.TurnChannelKnob(3);

        Assert.Equal("Everyone", test.Start().Channel!.Name);
    }

    [Fact, Trait(Section, "CPS 2.46.3.46")]
    public void Ptt_calls_the_contact_of_the_channel_until_it_is_released()
    {
        var radio = TestRadio.Started();

        radio.Press(ControlKind.Ptt);
        Assert.Equal(RadioState.Transmitting, radio.State);
        Assert.Equal(("Class", 446.025m), (radio.Transmission!.Contact!.Name, radio.Transmission.FrequencyMhz));

        radio.Release(ControlKind.Ptt);
        Assert.Equal(RadioState.Idle, radio.State);
        Assert.Null(radio.Transmission);
    }

    [Fact]
    public void Turning_the_knob_does_not_change_a_transmission_that_is_in_progress()
    {
        var radio = TestRadio.Started();
        radio.Press(ControlKind.Ptt);

        radio.TurnChannelKnob(2);

        Assert.Equal("Class", radio.Transmission!.Channel.Name);
    }

    [Theory]
    [InlineData(0, 6, TransmitBlock.UnprogrammedChannel), Trait(Section, "Guide 5.5.2")]
    [InlineData(1, 2, TransmitBlock.ReceiveOnlyChannel), Trait(Section, "CPS 2.46.1.39")]
    public void Ptt_does_nothing_on_a_channel_that_cannot_transmit(int zone, int position, TransmitBlock block)
    {
        var radio = TestRadio.Started();
        radio.SelectZone(zone);
        radio.TurnChannelKnob(position);

        radio.Press(ControlKind.Ptt);
        Assert.Equal((RadioState.Idle, block), (radio.State, radio.TransmitBlock));

        radio.Release(ControlKind.Ptt);
        Assert.Equal(block, radio.TransmitBlock);
        radio.TurnChannelKnob(1);
        Assert.Null(radio.TransmitBlock);
    }

    [Fact, Trait(Section, "CPS 2.46.3.46")]
    public void Ptt_does_nothing_on_a_digital_channel_without_a_contact()
    {
        var radio = TestRadio.Started((FirstChannel + ".contact", null));

        radio.Press(ControlKind.Ptt);

        Assert.Equal((RadioState.Idle, TransmitBlock.NoContact), (radio.State, radio.TransmitBlock));
    }

    [Fact, Trait(Section, "CPS 2.46.3.37 and 2.46.3.38")]
    public void The_time_out_timer_ends_a_transmission_and_the_rekey_delay_blocks_the_next_one()
    {
        var test = new TestRadio(
            (FirstChannel + ".timeOutTimerSeconds", "15"), (FirstChannel + ".rekeyDelaySeconds", "3"));
        var radio = test.Start();
        radio.Press(ControlKind.Ptt);

        test.Clock.Advance(TimeSpan.FromSeconds(14));
        Assert.Equal(RadioState.Transmitting, radio.State);
        test.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(RadioState.Idle, radio.State);

        radio.Release(ControlKind.Ptt);
        radio.Press(ControlKind.Ptt);
        Assert.Equal((RadioState.Idle, TransmitBlock.RekeyDelay), (radio.State, radio.TransmitBlock));

        radio.Release(ControlKind.Ptt);
        test.Clock.Advance(TimeSpan.FromSeconds(3));
        radio.Press(ControlKind.Ptt);
        Assert.Equal(RadioState.Transmitting, radio.State);
    }

    [Fact, Trait(Section, "CPS 2.46.3.37")]
    public void Each_transmission_gets_the_whole_time()
    {
        var test = new TestRadio((FirstChannel + ".timeOutTimerSeconds", "15"));
        var radio = test.Start();
        radio.Press(ControlKind.Ptt);
        test.Clock.Advance(TimeSpan.FromSeconds(10));
        radio.Release(ControlKind.Ptt);
        radio.Press(ControlKind.Ptt);

        test.Clock.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(RadioState.Transmitting, radio.State);
    }

    [Fact, Trait(Section, "CPS 2.46.3.37")]
    public void An_infinite_time_out_never_ends_a_transmission()
    {
        var test = new TestRadio(($"zones[0].channels[{TestRadio.AnalogueChannel - 1}].timeOutTimerSeconds", "\"infinite\""));
        var radio = test.Start();
        radio.TurnChannelKnob(TestRadio.AnalogueChannel);
        radio.Press(ControlKind.Ptt);

        test.Clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(RadioState.Transmitting, radio.State);
    }

    [Fact, Trait(Section, "Guide 5.6")]
    public void A_call_is_received_until_it_ends()
    {
        var radio = TestRadio.Started();

        radio.StartReceiving(GroupCall);
        Assert.Equal((RadioState.Receiving, GroupCall), (radio.State, radio.IncomingCall));

        radio.StopReceiving();
        Assert.Equal((RadioState.Idle, null), (radio.State, radio.IncomingCall));
    }

    [Fact]
    public void A_new_call_can_follow_another_directly()
    {
        var radio = TestRadio.Started();
        radio.StartReceiving(GroupCall);

        radio.StartReceiving(PrivateCall);

        Assert.Equal((RadioState.Receiving, PrivateCall), (radio.State, radio.IncomingCall));
    }

    [Fact]
    public void A_radio_that_transmits_or_is_off_hears_nothing()
    {
        var radio = TestRadio.Started();
        radio.Press(ControlKind.Ptt);
        radio.StartReceiving(GroupCall);
        Assert.Equal((RadioState.Transmitting, null), (radio.State, radio.IncomingCall));

        radio.TurnVolumeKnob(0);
        radio.StartReceiving(GroupCall);
        Assert.Equal((RadioState.Off, null), (radio.State, radio.IncomingCall));
    }

    [Fact]
    public void Changing_the_channel_ends_a_received_call()
    {
        var radio = TestRadio.Started();
        radio.StartReceiving(GroupCall);

        radio.TurnChannelKnob(2);

        Assert.Equal(RadioState.Idle, radio.State);
    }

    public static TheoryData<string, CallType?, ChannelActivity, bool> AdmitCases => new()
    {
        { "always", CallType.Private, ChannelActivity.SameColorCode, true },
        { "channelFree", null, ChannelActivity.None, true },
        { "channelFree", CallType.Group, ChannelActivity.None, false },
        { "channelFree", null, ChannelActivity.Other, false },
        { "colorCodeFree", null, ChannelActivity.Other, true },
        { "colorCodeFree", null, ChannelActivity.SameColorCode, false },
        { "colorCodeFree", CallType.Group, ChannelActivity.None, true },
        { "colorCodeFree", CallType.Private, ChannelActivity.None, false },
    };

    [Theory, Trait(Section, "CPS 2.46.3.39")]
    [MemberData(nameof(AdmitCases))]
    public void Admit_criteria_decide_whether_ptt_works_on_a_busy_channel(
        string criteria, CallType? incoming, ChannelActivity activity, bool admitted)
    {
        var radio = TestRadio.Started((FirstChannel + ".admitCriteria", $"\"{criteria}\""));
        radio.SetChannelActivity(activity);
        if (incoming is not null)
        {
            radio.StartReceiving(new(incoming, 2));
        }

        radio.Press(ControlKind.Ptt);

        Assert.Equal(admitted ? null : TransmitBlock.ChannelBusy, radio.TransmitBlock);
        Assert.Equal(admitted, radio.State == RadioState.Transmitting);
    }

    [Theory, Trait(Section, "Guide 5.7.22.1, CPS 2.4.15.2")]
    [InlineData("4123", 4)]
    [InlineData("0321", 10)]
    public void The_knob_and_the_side_buttons_enter_the_password(string password, int knob)
    {
        var radio = TestRadio.Started(("general.password", $"\"{password}\""));
        Assert.Equal(RadioState.EnteringPassword, radio.State);

        Enter(radio, knob, password[1..]);

        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact, Trait(Section, "DP4401 Ex guide, Password Lock Features")]
    public void Turning_the_knob_after_the_second_digit_changes_nothing()
    {
        var radio = TestRadio.Started(("general.password", "\"4123\""));
        radio.TurnChannelKnob(4);
        Click(radio, ControlKind.Side1);

        radio.TurnChannelKnob(9);
        Click(radio, ControlKind.Side2);
        Click(radio, ControlKind.Side3);

        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact, Trait(Section, "Guide 5.7.22, CPS 2.4.15.1")]
    public void Three_wrong_passwords_lock_the_radio_for_15_minutes()
    {
        var (test, radio) = Locked();

        radio.Press(ControlKind.Ptt);
        radio.StartReceiving(GroupCall);
        Assert.Equal(RadioState.Locked, radio.State);

        test.Clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Equal(RadioState.Locked, radio.State);
        test.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(RadioState.EnteringPassword, radio.State);

        Enter(radio, 1, "111");
        Assert.Equal(RadioState.EnteringPassword, radio.State);
        Enter(radio, 4, "123");
        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact, Trait(Section, "Guide 5.7.22.2")]
    public void Switching_a_locked_radio_off_and_on_starts_the_15_minutes_again()
    {
        var (test, radio) = Locked();
        test.Clock.Advance(TimeSpan.FromMinutes(14));
        radio.TurnVolumeKnob(0);
        test.Start();
        Assert.Equal(RadioState.Locked, radio.State);

        test.Clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Equal(RadioState.Locked, radio.State);
        test.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(RadioState.EnteringPassword, radio.State);
    }

    [Fact, Trait(Section, "CPS 2.4.15.1")]
    public void Switching_off_does_not_give_more_password_attempts()
    {
        var test = new TestRadio(("general.password", "\"4123\""));
        var radio = test.Start();
        Enter(radio, 1, "111");
        Enter(radio, 1, "111");
        radio.TurnVolumeKnob(0);
        test.Start();

        Enter(radio, 1, "111");

        Assert.Equal(RadioState.Locked, radio.State);
    }

    [Fact]
    public void A_model_without_a_menu_cannot_open_one()
    {
        var radio = TestRadio.Started();

        radio.OpenMenu();

        Assert.Equal(RadioState.Idle, radio.State);
    }

    [Fact]
    public void Changes_are_announced_also_when_a_timer_makes_them()
    {
        var test = new TestRadio();
        var states = new List<RadioState>();
        test.Radio.Changed += () => states.Add(test.Radio.State);

        test.Start();

        Assert.Equal([RadioState.StartingUp, RadioState.Idle], states);
    }

    private static (TestRadio Test, Radio Radio) Locked()
    {
        var test = new TestRadio(("general.password", "\"4123\""));
        var radio = test.Start();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Equal(RadioState.EnteringPassword, radio.State);
            Enter(radio, 1, "111");
        }
        Assert.Equal(RadioState.Locked, radio.State);
        return (test, radio);
    }

    private static void Enter(Radio radio, int knob, string sideButtons)
    {
        radio.TurnChannelKnob(knob);
        foreach (var digit in sideButtons)
        {
            Click(radio, ControlKind.Side1 + (digit - '1'));
        }
    }

    private static void Click(Radio radio, ControlKind control)
    {
        radio.Press(control);
        radio.Release(control);
    }
}
