using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Radios;

public class MessageTests
{
    private readonly TestRadio _tetra = new("PT580H Plus", "hytera-pt580h-plus.json");
    private readonly TestRadio _hp785 = new("HP785", "hytera-hp785.json");

    [Fact]
    public void A_status_message_goes_out_with_its_number()
    {
        var radio = _tetra.Start();
        RadioMessage? sent = null;
        radio.DeliverMessage = (_, message) =>
        {
            sent = message;
            return true;
        };

        Choose(radio, path: [1, 0, 0, 1, 1]);

        Assert.Equal((2, "Group A"), (sent!.Status, sent.Contact.Name));
        Assert.Equal((RadioState.Idle, NoticeKind.MessageSent), (radio.State, radio.Notice!.Kind));
        Assert.Same(sent, Assert.Single(radio.Outbox));
    }

    [Fact]
    public void The_user_types_a_message_and_sends_it()
    {
        var radio = _hp785.Start();

        Choose(radio, path: [3, 0]);
        Type(radio, RadioKey.Digit7, RadioKey.Digit7, RadioKey.Digit7, RadioKey.Digit7, RadioKey.MenuOk);
        Assert.Equal("Student 1", radio.Menu!.Title);
        Type(radio, RadioKey.Digit6, RadioKey.Digit6, RadioKey.Digit6, RadioKey.Digit5, RadioKey.Digit5);
        Assert.Equal("OK_", radio.Menu.Text);
        Type(radio, RadioKey.MenuOk);

        var sent = Assert.Single(radio.Outbox);
        Assert.Equal(("OK", "Student 1"), (sent.Text, sent.Contact.Name));
    }

    [Fact]
    public void An_empty_message_is_not_sent()
    {
        var radio = _hp785.Start();

        Choose(radio, path: [3, 0, 0, 0]);

        Assert.Empty(radio.Outbox);
        Assert.Equal(RadioState.Menu, radio.State);
    }

    [Fact]
    public void A_message_that_does_not_arrive_is_reported()
    {
        var radio = _tetra.Start();
        radio.DeliverMessage = (_, _) => false;

        Choose(radio, path: [1, 0, 0, 0, 0]);

        Assert.Equal(NoticeKind.MessageNotSent, radio.Notice!.Kind);
    }

    [Fact]
    public void An_unread_message_shows_until_it_is_read_and_can_be_answered()
    {
        var radio = _tetra.Start();
        Assert.True(radio.ReceiveMessage(2, 100, "Arrived", 2));
        Assert.Equal((true, NoticeKind.NewMessage), (radio.HasUnreadMessages, radio.Notice!.Kind));

        Choose(radio, path: [1, 1]);
        Assert.Equal("● Student 2", radio.Menu!.Rows[0].Label);
        Type(radio, RadioKey.MenuOk);
        Assert.Equal(("Student 2, Class", "Arrived", false), (radio.Menu.Title, radio.Menu.Text, radio.HasUnreadMessages));

        Type(radio, RadioKey.MenuOk, RadioKey.Digit2, RadioKey.MenuOk);
        Assert.Equal(("A", "Student 2"), (radio.Outbox[0].Text, radio.Outbox[0].Contact.Name));
    }

    [Fact]
    public void A_full_inbox_takes_no_more()
    {
        var radio = _tetra.Start();
        for (var number = 0; number < Radio.MaxReceivedMessages; number++)
        {
            Assert.True(radio.ReceiveMessage(2, null, $"{number}"));
        }

        Assert.True(radio.IsInboxFull);
        Assert.False(radio.ReceiveMessage(2, null, "One more"));

        Choose(radio, path: [1, 1, 0, 2]);
        Assert.Empty(radio.Inbox);
        Assert.Equal(MenuOption.Empty, radio.Menu!.Rows[0].Label);
    }

    [Fact]
    public void The_hp785_shows_the_messages_with_one_contact_together()
    {
        var radio = _hp785.Start();
        radio.ReceiveMessage(1, null, "WHERE");
        _hp785.Clock.Advance(TimeSpan.FromMinutes(1));
        Choose(radio, path: [3, 1, 0, 0]);
        Type(radio, RadioKey.Digit4, RadioKey.MenuOk);

        _hp785.Clock.Advance(TimeSpan.FromMinutes(1));
        Choose(radio, path: [3, 1]);
        Assert.Single(radio.Menu!.Rows);
        Type(radio, RadioKey.MenuOk);
        Assert.Equal("→ G\n← WHERE", radio.Menu.Text);

        Type(radio, RadioKey.Down, RadioKey.Down, RadioKey.MenuOk);
        Assert.Empty(radio.Inbox.Concat(radio.Outbox));
    }

    [Fact]
    public void A_radio_without_messages_does_not_take_them() =>
        Assert.False(TestRadio.Started().ReceiveMessage(2, null, "Hello"));

    [Fact]
    public void The_call_log_has_dialed_received_and_missed_calls()
    {
        var radio = _tetra.Start();
        var hangTime = radio.Configuration.General.PrivateCallHangTime;

        Talk(radio);
        Talk(radio);
        _tetra.Clock.Advance(hangTime);
        radio.StartReceiving(new(CallType.Private, 2));
        radio.StopReceiving();
        Talk(radio);
        _tetra.Clock.Advance(hangTime);
        Assert.False(radio.HasMissedCalls);
        radio.StartReceiving(new(CallType.Private, 1));
        radio.StopReceiving();
        radio.StartReceiving(new(CallType.Private, 1));
        radio.StopReceiving();
        _tetra.Clock.Advance(hangTime);

        Assert.Equal(
            [(CallDirection.Missed, "Student 1"), (CallDirection.Received, "Student 2"), (CallDirection.Dialed, "Class")],
            radio.CallLog.Select(call => (call.Direction, call.Contact.Name)));
        Assert.True(radio.HasMissedCalls);

        Choose(radio, path: [2, 2]);
        Assert.False(radio.HasMissedCalls);
        radio.Press(ControlKind.Ptt);
        Assert.Equal("Student 1", radio.Transmission!.Contact!.Name);
    }

    [Fact]
    public void A_logged_call_can_be_deleted()
    {
        var radio = _tetra.Start();
        Talk(radio);

        Choose(radio, path: [2, 0, 0, 3]);

        Assert.Empty(radio.CallLog);
    }

    [Fact]
    public void The_hp785_has_one_list_of_calls()
    {
        var radio = _hp785.Start();
        Talk(radio);

        Choose(radio, path: [4, 0]);

        Assert.Equal([CallDirection.Dialed, CallType.Group, "100"], radio.Menu!.Rows.Take(3).Select(row => row.Label));
    }

    /// <summary>Opens the menu and selects one row after another.</summary>
    private static void Choose(Radio radio, int[] path)
    {
        radio.CloseMenu();
        Type(radio, RadioKey.MenuOk);
        foreach (var index in path)
        {
            Type(radio, [.. Enumerable.Repeat(RadioKey.Down, index), RadioKey.MenuOk]);
        }
    }

    private static void Talk(Radio radio)
    {
        radio.Press(ControlKind.Ptt);
        radio.Release(ControlKind.Ptt);
    }

    private static void Type(Radio radio, params RadioKey[] keys)
    {
        foreach (var key in keys)
        {
            radio.PressKey(key);
            radio.ReleaseKey(key);
        }
    }
}
