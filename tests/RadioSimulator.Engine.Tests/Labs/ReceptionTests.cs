using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>Who hears a call. The sections are from the CPS help, MN006055A01-AB.</summary>
public class ReceptionTests
{
    private const string Section = "Section";
    private const string First = TestLab.FirstChannel;
    private const string Analogue = TestLab.AnalogueChannel;

    [Fact]
    public void A_radio_with_the_same_settings_hears_the_call()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2));

        caller.Talk();

        Assert.Equal(RadioState.Receiving, receiver.Radio.State);
        Assert.Equal(new IncomingCall(CallType.Group, 1, GroupId: 100), receiver.Radio.IncomingCall);
        Assert.Equal(new Reception(null, Quality.Good), receiver.LastResult!.Reception);

        caller.StopTalking();
        Assert.Equal(RadioState.Idle, receiver.Radio.State);
        Assert.False(lab.Lab.LastCall!.IsActive);
    }

    [Theory, Trait(Section, "2.46")]
    [InlineData(First + ".rxFrequencyMhz", "446.1", MissReason.DifferentFrequency, "446.025", "446.1")]
    [InlineData(First + ".colorCode", "2", MissReason.DifferentColorCode, "1", "2")]
    public void One_wrong_setting_gives_its_reason(string path, string value, MissReason reason, string sent, string expected)
    {
        // The transmit frequency follows, so that the channel stays direct.
        var changes = path.EndsWith("rxFrequencyMhz")
            ? new[] { (path, (string?)value), (First + ".txFrequencyMhz", value) }
            : [(path, value)];
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2, 0, changes));

        caller.Talk();

        Assert.Equal(RadioState.Idle, receiver.Radio.State);
        var reception = receiver.LastResult!.Reception;
        Assert.Equal((reason, sent, expected), (reception.Miss, Text(reception.Sent), Text(reception.Expected)));
    }

    [Fact, Trait(Section, "2.46.1.1")]
    public void An_analogue_channel_does_not_hear_a_digital_call()
    {
        var lab = new TestLab();
        var caller = lab.Add(1);
        var receiver = lab.Add(2, 0, (Analogue + ".rxFrequencyMhz", "446.025"));
        receiver.Radio.TurnChannelKnob(TestLab.AnaloguePosition);

        caller.Talk();

        Assert.Equal(MissReason.DifferentMode, receiver.LastResult!.Reception.Miss);
        Assert.Equal(ChannelActivity.Other, receiver.Radio.ChannelActivity);
    }

    [Fact, Trait(Section, "2.46.1.47")]
    public void A_different_slot_does_not_stop_a_direct_call()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2, 0, (First + ".timeSlot", "2")));

        caller.Talk();

        Assert.True(receiver.LastResult!.Reception.IsHeard);
    }

    [Theory, Trait(Section, "2.46.3.18")]
    [InlineData("\"Group A\"", "\"All groups\"", true)]
    [InlineData("\"Class\"", null, true)]
    [InlineData("\"Group A\"", null, false)]
    [InlineData(null, null, false)]
    public void A_group_call_needs_the_contact_or_the_group_list(string? contact, string? groupList, bool isHeard)
    {
        var lab = new TestLab();
        var caller = lab.Add(1);
        var receiver = lab.Add(2, 0, (First + ".contact", contact), (First + ".rxGroupList", groupList));

        caller.Talk();

        Assert.Equal(isHeard ? null : MissReason.AnotherGroup, receiver.LastResult!.Reception.Miss);
        Assert.Equal(isHeard ? ChannelActivity.None : ChannelActivity.SameColorCode, receiver.Radio.ChannelActivity);
    }

    [Fact, Trait(Section, "2.42.5.1")]
    public void Only_the_called_radio_hears_a_private_call()
    {
        var lab = new TestLab();
        var (caller, called, other) = (lab.Add(1), lab.Add(2), lab.Add(3));
        caller.Radio.TurnChannelKnob(4);

        caller.Talk();

        Assert.Equal(CallType.Private, called.Radio.IncomingCall!.CallType);
        Assert.Equal(new Reception(MissReason.AnotherRadio, null, 2, 3), other.LastResult!.Reception);
    }

    [Fact, Trait(Section, "2.42.5.3")]
    public void Every_radio_hears_an_all_call()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2, 0, (First + ".contact", null), (First + ".rxGroupList", null)));
        caller.Radio.TurnChannelKnob(3);

        caller.Talk();

        Assert.Equal(CallType.All, receiver.Radio.IncomingCall!.CallType);
    }

    [Theory, Trait(Section, "2.46.3.2")]
    [InlineData("txTplHz", "100", "rxTplHz", "100", true)]
    [InlineData("txTplHz", "100", "rxTplHz", "103.5", false)]
    [InlineData("txDpl", "\"023\"", "rxDpl", "\"023\"", true)]
    [InlineData("txDpl", "\"023\"", "rxDpl", "\"025\"", false)]
    [InlineData("txTplHz", "100", "rxDpl", "\"025\"", false)]
    [InlineData("txTplHz", "100", "squelch", "\"normal\"", true)]
    [InlineData("squelch", "\"normal\"", "rxTplHz", "100", false)]
    public void An_analogue_call_needs_the_same_tone_or_code(
        string sentField, string sent, string expectedField, string expected, bool isHeard)
    {
        var lab = new TestLab();
        var caller = lab.Add(1, 0, ($"{Analogue}.{sentField}", sent));
        var receiver = lab.Add(2, 0, ($"{Analogue}.{expectedField}", expected));
        caller.Radio.TurnChannelKnob(TestLab.AnaloguePosition);
        receiver.Radio.TurnChannelKnob(TestLab.AnaloguePosition);

        caller.Talk();

        Assert.Equal(isHeard ? null : MissReason.DifferentTone, receiver.LastResult!.Reception.Miss);
    }

    [Fact, Trait(Section, "2.6.2.1")]
    public void The_monitor_opens_a_channel_with_a_tone()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2, 0, (Analogue + ".rxTplHz", "100")));
        caller.Radio.TurnChannelKnob(TestLab.AnaloguePosition);
        receiver.Radio.TurnChannelKnob(TestLab.AnaloguePosition);
        receiver.Click(ControlKind.Side1);
        Assert.True(receiver.Radio.IsMonitoring);

        caller.Talk();

        Assert.True(receiver.LastResult!.Reception.IsHeard);
        Assert.Equal(RadioState.Receiving, receiver.Radio.State);
    }

    [Fact, Trait(Section, "2.46.1.4")]
    public void An_analogue_call_needs_the_same_bandwidth()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2, 0, (Analogue + ".bandwidthKhz", "25")));
        caller.Radio.TurnChannelKnob(TestLab.AnaloguePosition);
        receiver.Radio.TurnChannelKnob(TestLab.AnaloguePosition);

        caller.Talk();

        Assert.Equal(new Reception(MissReason.DifferentBandwidth, null, 12.5m, 25m), receiver.LastResult!.Reception);
    }

    [Theory]
    [InlineData("high", 3, Quality.Good)]
    [InlineData("high", 4, Quality.Moderate)]
    [InlineData("high", 6, Quality.Bad)]
    [InlineData("high", 6.1, null)]
    [InlineData("low", 2, Quality.Good)]
    [InlineData("low", 3, Quality.Moderate)]
    [InlineData("low", 4, Quality.Bad)]
    [InlineData("low", 4.1, null)]
    public void Distance_and_power_decide_the_quality(string power, double kilometres, Quality? quality)
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1, 0, (First + ".power", $"\"{power}\"")), lab.Add(2, kilometres));

        caller.Talk();

        Assert.Equal(
            new Reception(quality is null ? MissReason.OutOfRange : null, quality), receiver.LastResult!.Reception);
    }

    [Theory, Trait(Section, "2.10.3")]
    [InlineData("""{ "type": "basic", "basicKey": 7 }""", null, Quality.Good)]
    [InlineData("""{ "type": "basic", "basicKey": 8 }""", null, Quality.Bad)]
    [InlineData("""{ "type": "none" }""", null, Quality.Bad)]
    public void Basic_privacy_needs_the_same_key(string privacy, MissReason? miss, Quality quality) =>
        AssertPrivacy("""{ "type": "basic", "basicKey": 7 }""", null, privacy, new(miss, quality) { IsScrambled = quality == Quality.Bad });

    [Theory, Trait(Section, "2.10.3.5 and 2.10.3.7")]
    [InlineData(1, "AB", null)]
    [InlineData(1, "00ab", null)]
    [InlineData(1, "CD", null)]
    [InlineData(2, "AB", MissReason.UnknownPrivacyKey)]
    public void Enhanced_privacy_needs_the_same_key_id_and_value(int id, string value, MissReason? miss)
    {
        var isOther = value == "CD";
        AssertPrivacy(
            """{ "type": "enhanced", "keys": [{ "id": 1, "name": "Key", "value": "AB" }] }""", "\"Key\"",
            $$"""{ "type": "enhanced", "keys": [{ "id": {{id}}, "name": "Own", "value": "{{value}}" }] }""",
            miss is null
                ? new(null, isOther ? Quality.Bad : Quality.Good) { IsScrambled = isOther }
                : new(miss, null, 1));
    }

    private static void AssertPrivacy(string sent, string? key, string own, Reception expected)
    {
        var lab = new TestLab();
        var caller = lab.Add(1, 0, ("privacy", sent), (First + ".privacy", "true"), (First + ".privacyKey", key));
        // The receiver doesn't scramble its own voice, and doesn't need to.
        var receiver = lab.Add(2, 0, ("privacy", own));

        caller.Talk();

        Assert.Equal(expected, receiver.LastResult!.Reception);
        Assert.Equal(expected.IsHeard, receiver.Radio.IncomingCall?.IsEncrypted ?? false);
    }

    [Fact]
    public void A_radio_that_is_off_or_talks_does_not_hear()
    {
        var lab = new TestLab();
        var (caller, off, talking, empty) = (lab.Add(1), lab.Add(2), lab.Add(3), lab.Add(4));
        off.Radio.TurnVolumeKnob(0);
        empty.Radio.TurnChannelKnob(16);
        talking.Talk();

        caller.Talk();

        Assert.Equal(MissReason.RadioOff, lab.Lab.LastCall!.Receptions[off].Miss);
        Assert.Equal(MissReason.Transmitting, lab.Lab.LastCall.Receptions[talking].Miss);
        Assert.Equal(MissReason.UnprogrammedChannel, lab.Lab.LastCall.Receptions[empty].Miss);
    }

    [Fact]
    public void A_radio_stays_with_the_call_that_it_plays()
    {
        var lab = new TestLab();
        var (first, second, receiver) = (lab.Add(1), lab.Add(2), lab.Add(3));
        first.Talk();
        second.Talk();

        Assert.Equal(1, receiver.Radio.IncomingCall!.CallerId);
        Assert.Equal(MissReason.InAnotherCall, lab.Lab.LastCall!.Receptions[receiver].Miss);

        first.StopTalking();
        Assert.Equal(2, receiver.Radio.IncomingCall!.CallerId);
    }

    [Fact]
    public void A_radio_joins_a_call_after_it_changes_its_channel_or_comes_closer()
    {
        var lab = new TestLab();
        var (caller, receiver) = (lab.Add(1), lab.Add(2, 10));
        receiver.Radio.TurnChannelKnob(9);
        caller.Talk();

        receiver.Radio.TurnChannelKnob(1);
        Assert.Equal(MissReason.OutOfRange, receiver.LastResult!.Reception.Miss);
        lab.Lab.Move(receiver, new(1, 0));
        Assert.Equal(RadioState.Receiving, receiver.Radio.State);
        receiver.Radio.TurnChannelKnob(9);

        Assert.Equal(RadioState.Idle, receiver.Radio.State);
        Assert.True(receiver.LastResult.Reception.IsHeard);
    }

    [Theory]
    [InlineData("""{ "formatVersion": 1 }""", ProblemKind.Missing)]
    [InlineData("nothing", ProblemKind.NotJson)]
    public void Wrong_quality_rules_are_reported(string json, ProblemKind kind)
    {
        var (rules, problems) = QualityRules.Read(json);

        Assert.Null(rules);
        Assert.All(problems, problem => Assert.Equal(kind, problem.Kind));
    }

    private static string? Text(object? value) => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
}
