using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using static RadioSimulator.Engine.Radios.RadioKey;
using Range = RadioSimulator.Engine.Air.Range;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>The signal value and the notifications of the R7 (R7 guide, 44.1, 8.3 and 10.4).</summary>
public class HomeScreenTests
{
    private const int PrivateChannel = 4;

    private readonly TestLab _lab = new();

    [Fact]
    public void Left_and_right_three_times_show_the_signal_of_a_call()
    {
        var (caller, r7) = (_lab.Add(1), AddR7(kilometres: 2));

        Type(r7, Left, Left, Left, Right, Right, Right);

        Assert.True(r7.Radio.IsShowingSignal);
        Assert.Null(r7.Radio.SignalDbm);
        caller.Talk();
        Assert.Equal(Range.DbmAt(2, 4), r7.Radio.SignalDbm);
        _lab.Lab.Move(r7, new(4, 0));
        Assert.Equal(-124, r7.Radio.SignalDbm);
        _lab.Lab.Move(r7, new(4.1, 0));
        Assert.Null(r7.Radio.SignalDbm);
        caller.StopTalking();

        Type(r7, Back);
        Assert.False(r7.Radio.IsShowingSignal);
    }

    [Fact]
    public void The_signal_counts_also_when_the_radio_does_not_play_it()
    {
        var caller = _lab.Add(1, 0, (TestLab.FirstChannel + ".colorCode", "7"));
        var r7 = AddR7(kilometres: 1);

        caller.Talk();

        Assert.Equal(RadioState.Idle, r7.Radio.State);
        Assert.NotNull(r7.Radio.SignalDbm);
        r7.Radio.TurnChannelKnob(2);
        Assert.Null(r7.Radio.SignalDbm);
    }

    [Fact]
    public void Other_or_slow_keys_do_not_show_the_signal()
    {
        var r7 = AddR7();

        Type(r7, Left, Left, Right, Left, Right, Right, Right);
        Assert.False(r7.Radio.IsShowingSignal);
        Type(r7, Left, Left, Left);
        _lab.Clock.Advance(Radio.SignalKeysTime + TimeSpan.FromSeconds(1));
        Type(r7, Right, Right, Right);

        Assert.False(r7.Radio.IsShowingSignal);
    }

    [Fact]
    public void One_missed_call_opens_with_down_and_ok()
    {
        var (caller, r7) = (_lab.Add(1), AddR7());
        Miss(caller, r7);
        var missed = Assert.Single(r7.Radio.Notifications);
        Assert.Equal((NotificationKind.MissedCall, 1), (missed.Kind, missed.Caller.CallId));

        Type(r7, MenuOk);
        Assert.Null(r7.Radio.Menu!.Title);
        Type(r7, Back, Down);
        Assert.True(r7.Radio.IsNotificationSelected);
        Type(r7, MenuOk);

        Assert.Equal(NotificationKind.MissedCall, r7.Radio.Menu!.Title);
        Assert.Equal("1", r7.Radio.Menu.Rows[1].Label);
        Assert.Empty(r7.Radio.Notifications);
        Type(r7, Back);
        Assert.Equal(RadioState.Idle, r7.Radio.State);
    }

    [Fact]
    public void Several_notifications_open_as_a_list_with_the_newest_first()
    {
        var (caller, r7) = (_lab.Add(1), AddR7());
        Miss(caller, r7);
        caller.Radio.TurnChannelKnob(1);
        caller.Radio.Press(ControlKind.Emergency);
        _lab.Clock.Advance(caller.Radio.Configuration.Buttons.EmergencyShortPress);
        caller.Radio.Release(ControlKind.Emergency);
        _lab.Clock.Advance(TimeSpan.FromSeconds(20));

        Assert.Equal([NotificationKind.Emergency, NotificationKind.MissedCall], r7.Radio.Notifications.Select(item => item.Kind));
        Type(r7, Down, MenuOk);
        Assert.Equal((MenuOption.Notifications, 2), (r7.Radio.Menu!.Title, r7.Radio.Menu.Rows.Count));
        Type(r7, MenuOk);
        Assert.Equal(NotificationKind.Emergency, r7.Radio.Menu.Title);
        Type(r7, Back);

        Assert.Single(r7.Radio.Menu.Rows);
    }

    [Fact]
    public void An_answered_call_and_another_model_give_no_notification()
    {
        var (caller, r7) = (_lab.Add(1), AddR7());
        caller.Radio.TurnChannelKnob(PrivateChannel);
        r7.Radio.TurnChannelKnob(PrivateChannel);
        caller.Talk();
        caller.StopTalking();
        r7.Talk();
        r7.StopTalking();
        _lab.Clock.Advance(TimeSpan.FromSeconds(20));

        Assert.Empty(r7.Radio.Notifications);
        Assert.Empty(caller.Radio.Notifications);
        Type(r7, Down);
        Assert.False(r7.Radio.IsNotificationSelected);
    }

    private LabRadio AddR7(double kilometres = 1) => _lab.Add("R7", "student-3.json", 2, kilometres);

    private void Miss(LabRadio caller, LabRadio r7)
    {
        caller.Radio.TurnChannelKnob(PrivateChannel);
        r7.Radio.TurnChannelKnob(PrivateChannel);
        caller.Talk();
        caller.StopTalking();
        _lab.Clock.Advance(TimeSpan.FromSeconds(20));
        r7.Radio.TurnChannelKnob(1);
    }

    private static void Type(LabRadio radio, params RadioKey[] keys)
    {
        foreach (var key in keys)
        {
            radio.Radio.PressKey(key);
            radio.Radio.ReleaseKey(key);
        }
    }
}
