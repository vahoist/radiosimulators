using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>Calls between radios. The sections are from the CPS help, MN006055A01-AB.</summary>
public class CallTests
{
    private const string Section = "Section";
    private const string First = TestLab.FirstChannel;
    private const int GroupAPosition = 2;
    private const int StudentTwoPosition = 4;

    [Fact, Trait(Section, "2.4.1.21")]
    public void Ptt_answers_the_group_during_the_hang_time()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2));
        caller.Radio.TurnChannelKnob(GroupAPosition);
        caller.Talk();
        caller.StopTalking();

        receiver.Talk();
        Assert.Equal("Group A", receiver.Radio.Transmission!.Contact!.Name);
        receiver.StopTalking();
        lab.Clock.Advance(receiver.Radio.Configuration.General.GroupCallHangTime);
        receiver.Talk();

        Assert.Equal("Class", receiver.Radio.Transmission!.Contact!.Name);
    }

    [Fact, Trait(Section, "2.4.1.22")]
    public void Ptt_answers_the_caller_of_a_private_call()
    {
        var lab = new TestLab();
        var (caller, receiver, other) = (lab.Add(1), lab.Add(2), lab.Add(3));
        caller.Radio.TurnChannelKnob(StudentTwoPosition);
        caller.Talk();
        caller.StopTalking();

        receiver.Talk();

        // Radio 1 isn't in the contacts of radio 2, so its ID takes the place of the name.
        Assert.Equal(new Contact("1", CallType.Private, 1), receiver.Radio.Transmission!.Contact);
        Assert.Equal(RadioState.Receiving, caller.Radio.State);
        Assert.Equal(MissReason.AnotherRadio, other.LastResult!.Reception.Miss);
    }

    [Fact, Trait(Section, "Keypad guide, pp. 25–26")]
    public void Nobody_can_answer_an_all_call()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2));
        caller.Radio.TurnChannelKnob(3);
        caller.Talk();
        caller.StopTalking();

        receiver.Talk();

        Assert.Equal("Class", receiver.Radio.Transmission!.Contact!.Name);
    }

    [Theory, Trait(Section, "2.46.3.39")]
    [InlineData("always", "Class", true)]
    [InlineData("channelFree", "Class", false)]
    [InlineData("colorCodeFree", "Class", true)]
    [InlineData("always", "Group A", true)]
    [InlineData("channelFree", "Group A", false)]
    [InlineData("colorCodeFree", "Group A", false)]
    public void Admit_criteria_look_at_the_channel(string criteria, string ownGroup, bool canTalk)
    {
        var lab = new TestLab();
        var caller = lab.Add(1);
        var second = lab.Add(
            2, 0, (First + ".admitCriteria", $"\"{criteria}\""), (First + ".contact", $"\"{ownGroup}\""), (First + ".rxGroupList", null));
        caller.Talk();

        second.Talk();

        Assert.Equal(canTalk ? null : TransmitBlock.ChannelBusy, second.Radio.TransmitBlock);
    }

    [Theory, Trait(Section, "2.46.3.39")]
    [InlineData("100", true)]
    [InlineData("103.5", false)]
    public void Correct_pl_allows_talking_only_over_the_own_tone(string tone, bool canTalk)
    {
        const string Analogue = TestLab.AnalogueChannel;
        var lab = new TestLab();
        var caller = lab.Add(1, 0, (Analogue + ".txTplHz", tone));
        var second = lab.Add(2, 0, (Analogue + ".rxTplHz", "100"), (Analogue + ".admitCriteria", "\"correctPl\""));
        caller.Radio.TurnChannelKnob(TestLab.AnaloguePosition);
        second.Radio.TurnChannelKnob(TestLab.AnaloguePosition);
        caller.Talk();

        second.Talk();

        Assert.Equal(canTalk ? null : TransmitBlock.ChannelBusy, second.Radio.TransmitBlock);
    }

    [Theory, Trait(Section, "2.46.3.50")]
    [InlineData("always", true)]
    [InlineData("followAdmitCriteria", false)]
    public void In_call_criteria_decide_during_a_call(string criteria, bool canTalk)
    {
        var lab = new TestLab();
        var caller = lab.Add(1);
        var second = lab.Add(2, 0, (First + ".admitCriteria", "\"channelFree\""), (First + ".inCallCriteria", $"\"{criteria}\""));
        caller.Talk();

        second.Talk();

        Assert.Equal(canTalk ? RadioState.Transmitting : RadioState.Receiving, second.Radio.State);
    }

    [Fact, Trait(Section, "2.46.3.14 and 2.28.1.7")]
    public void A_radio_that_hears_an_alarm_confirms_it()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2));
        var tones = new List<RadioTone>();
        caller.Radio.ToneSounded += tones.Add;

        caller.Radio.Press(ControlKind.Emergency);
        lab.Clock.Advance(TimeSpan.FromMilliseconds(100));
        caller.Radio.Release(ControlKind.Emergency);
        Assert.True(receiver.Radio.IncomingCall!.IsEmergency);
        lab.Clock.Advance(Lab.AlarmTime);

        Assert.Equal(RadioTone.EmergencyAcknowledged, tones[^1]);
        Assert.Equal(RadioState.Idle, receiver.Radio.State);
    }

    [Fact, Trait(Section, "2.28.1.7")]
    public void An_alarm_that_nobody_hears_is_not_confirmed()
    {
        var lab = new TestLab();
        var (caller, _) = (lab.Add(1), lab.Add(2, 50));
        var tones = new List<RadioTone>();
        caller.Radio.ToneSounded += tones.Add;

        caller.Radio.Press(ControlKind.Emergency);
        lab.Clock.Advance(TimeSpan.FromMilliseconds(100));
        caller.Radio.Release(ControlKind.Emergency);
        lab.Clock.Advance(Radio.EmergencyRetryTime);

        Assert.Equal([RadioTone.Negative], tones);
    }

    [Fact, Trait(Section, "2.49")]
    public void A_scanning_radio_stops_on_a_call_of_another_channel()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2));
        caller.Radio.TurnChannelKnob(TestLab.AnaloguePosition);
        caller.Talk();
        Assert.Equal(MissReason.DifferentFrequency, receiver.LastResult!.Reception.Miss);

        receiver.Click(ControlKind.Side3);

        Assert.Equal("Analogue", receiver.Radio.IncomingCall!.Channel!.Name);
        caller.StopTalking();
        // During the hang time PTT answers on the channel of the call (2.49.1.1).
        Assert.False(receiver.Radio.IsScanning);
        receiver.Talk();
        Assert.Equal("Analogue", receiver.Radio.Transmission!.Channel.Name);
        receiver.StopTalking();
        lab.Clock.Advance(TimeSpan.FromSeconds(10));
        Assert.True(receiver.Radio.IsScanning);
        Assert.Equal("Class", receiver.Radio.ActiveChannel!.Name);
    }

    [Fact, Trait(Section, "2.9.1.2")]
    public void An_open_menu_stops_the_scan()
    {
        var lab = new TestLab();
        var caller = lab.Add(1);
        var receiver = lab.Add("DP4800e", "student-3.json", 3);
        receiver.Click(ControlKind.Side3);
        receiver.Radio.OpenMenu();
        caller.Radio.TurnChannelKnob(TestLab.AnaloguePosition);

        caller.Talk();
        Assert.Equal(RadioState.Menu, receiver.Radio.State);
        receiver.Radio.CloseMenu();

        Assert.Equal(RadioState.Receiving, receiver.Radio.State);
    }

    [Theory, Trait(Section, "2.46.1.22")]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    public void Talkaround_connects_radios_without_a_repeater(bool callerIsDirect, bool receiverIsDirect, bool isHeard)
    {
        var lab = new TestLab();
        var talkaround = ("buttons.side1.shortPress", "\"repeaterTalkaround\"");
        // The slots differ, and talkaround ignores them.
        var (caller, receiver) = (lab.Add(1, 0, talkaround), lab.Add(2, 0, talkaround, (TestLab.RepeaterChannel + ".timeSlot", "2")));
        caller.Radio.SelectZone(1);
        receiver.Radio.SelectZone(1);
        if (callerIsDirect)
        {
            caller.Click(ControlKind.Side1);
        }
        if (receiverIsDirect)
        {
            receiver.Click(ControlKind.Side1);
        }

        caller.Talk();

        Assert.Equal(isHeard, receiver.Radio.State == RadioState.Receiving);
    }

    [Fact]
    public void A_removed_radio_leaves_no_call_behind()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2));
        caller.Talk();

        lab.Lab.Remove(caller);

        Assert.Equal(RadioState.Idle, receiver.Radio.State);
        Assert.Null(lab.Lab.LastCall);
    }

    [Fact]
    public void New_settings_restart_the_radio()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2, 0, (First + ".colorCode", "5")));
        caller.Talk();
        Assert.Equal(MissReason.DifferentColorCode, receiver.LastResult!.Reception.Miss);

        lab.Lab.Replace(receiver, receiver.Radio.Model, TestLab.Configuration("student-2.json"));
        Assert.Equal(RadioState.Off, receiver.Radio.State);
        receiver.Radio.TurnVolumeKnob(5);
        lab.Clock.Advance(Radio.StartUpTime);

        Assert.Equal(RadioState.Receiving, receiver.Radio.State);
    }
}
