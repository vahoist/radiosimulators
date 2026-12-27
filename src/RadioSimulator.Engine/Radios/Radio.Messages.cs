using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Radios;

/// <summary>
/// Text messages, status messages and the call log. "HP78X manual" is chapter 7 and 6.1–6.6 there, and "F4 manual" is
/// pp. 23–25 there.
/// </summary>
public sealed partial class Radio
{
    /// <summary>F4 manual, p. 24. The HP78X manual gives no number, so it is the same there.</summary>
    public const int MaxReceivedMessages = 50;

    /// <summary>F4 manual, p. 24</summary>
    public const int MaxSentMessages = 20;

    /// <summary>F4 manual, pp. 23–24: 140 bytes.</summary>
    public const int MaxMessageLength = 140;

    /// <summary>F4 manual, p. 25: 20 entries in each list.</summary>
    public const int MaxLoggedCalls = 20;

    // The newest one comes first.
    private readonly List<RadioMessage> _inbox = [];
    private readonly List<RadioMessage> _outbox = [];
    private readonly List<LoggedCall> _callLog = [];

    /// <summary>The caller of a private call that the user hasn't answered yet, or null.</summary>
    private Contact? _unansweredCaller;

    /// <summary>
    /// Carries a message to the other radios, and says whether it arrived. Null means that nothing around the radio is
    /// simulated, so every message arrives.
    /// </summary>
    public Func<Channel, RadioMessage, bool>? DeliverMessage { get; set; }

    public IReadOnlyList<RadioMessage> Inbox => _inbox;

    public IReadOnlyList<RadioMessage> Outbox => _outbox;

    public IReadOnlyList<LoggedCall> CallLog => _callLog;

    public bool HasMessages => Model.Menu.Any(entry => entry.Item == MenuItem.Messages);

    public bool HasUnreadMessages => _inbox.Any(message => !message.IsRead);

    public bool IsInboxFull => _inbox.Count == MaxReceivedMessages;

    /// <summary>The user hasn't looked at the list since the last missed call.</summary>
    public bool HasMissedCalls { get; private set; }

    /// <param name="senderId">The number of the radio that sends the message.</param>
    /// <param name="groupId">The group that the message is for, or null when it is only for this radio.</param>
    /// <returns>Whether the radio keeps the message. A full inbox takes no more (F4 manual, p. 24).</returns>
    public bool ReceiveMessage(int senderId, int? groupId, string text, int? status = null)
    {
        if (!IsReady || !HasMessages || IsInboxFull)
        {
            return false;
        }
        _inbox.Insert(0, new(ContactWith(CallType.Private, senderId), text, status, _clock.GetLocalNow())
        {
            Group = groupId is { } id ? ContactWith(CallType.Group, id) : null,
        });
        Sound(RadioTone.Alert);
        if (State == RadioState.Idle)
        {
            Show(NoticeKind.NewMessage);
        }
        OnChanged();
        return true;
    }

    private void SendMessage(Contact contact, string text, int? status)
    {
        CloseMenu();
        var message = new RadioMessage(contact, text, status, _clock.GetLocalNow()) { IsRead = true };
        var isSent = Channel is { Analog: null, RxOnly: false } channel
            && !IsOutOfService
            && DeliverMessage?.Invoke(channel, message) != false;
        _outbox.Insert(0, message);
        RemoveAfter(_outbox, MaxSentMessages);
        Confirm(isSent);
        Show(isSent ? NoticeKind.MessageSent : NoticeKind.MessageNotSent);
    }

    /// <summary>What a message says. The name of a status comes from the radio's own settings.</summary>
    private string TextOf(RadioMessage message) => message.Status is not { } status ? message.Text
        : Configuration.Tetra?.StatusMessages.FirstOrDefault(item => item.Number == status)?.Name ?? status.ToString();

    private void LogOutgoingCall(Contact? contact)
    {
        var isAnswer = IsSame(_reply?.Contact, contact);
        if (IsSame(_unansweredCaller, contact))
        {
            Log(CallDirection.Received, contact!);
            _unansweredCaller = null;
        }
        else if (contact is not null && !isAnswer)
        {
            Log(CallDirection.Dialed, contact);
        }
    }

    /// <summary>Call this before the radio forgets the last call.</summary>
    private void LogIncomingCall(IncomingCall call)
    {
        Contact? contact = call switch
        {
            { CallType: CallType.Private, CallerId: { } id } => ContactWith(CallType.Private, id),
            { CallType: CallType.Group, GroupId: { } id } => ContactWith(CallType.Group, id),
            _ => null,
        };
        if (contact is null || IsSame(_reply?.Contact, contact))
        {
            return;
        }
        MissUnansweredCall();
        if (contact.CallType == CallType.Private)
        {
            _unansweredCaller = contact;
        }
        else
        {
            Log(CallDirection.Received, contact);
        }
    }

    /// <summary>The manuals don't say when a call counts as missed. Here it is a private call that PTT didn't answer in time.</summary>
    private void MissUnansweredCall()
    {
        if (_unansweredCaller is { } caller)
        {
            _unansweredCaller = null;
            HasMissedCalls = true;
            Log(CallDirection.Missed, caller);
        }
    }

    private void Log(CallDirection direction, Contact contact)
    {
        _callLog.Insert(0, new(direction, contact, _clock.GetLocalNow()));
        if (_callLog.Count(call => call.Direction == direction) > MaxLoggedCalls)
        {
            _callLog.Remove(_callLog.Last(call => call.Direction == direction));
        }
    }

    private static bool IsSame(Contact? one, Contact? two) =>
        one is not null && two is not null && (one.CallType, one.CallId) == (two.CallType, two.CallId);

    private static void RemoveAfter<T>(List<T> list, int count)
    {
        if (list.Count > count)
        {
            list.RemoveRange(count, list.Count - count);
        }
    }

    private MenuScreen CallLogScreen(MenuItem item, CallDirection? direction)
    {
        if (direction is null or CallDirection.Missed)
        {
            HasMissedCalls = false;
        }
        return new(item, () => OrEmpty([.. _callLog.Where(call => direction is null || call.Direction == direction).Select(call =>
            new MenuRow(call.Contact.Name)
            {
                Contact = call.Contact,
                Select = () => Open(new(call.Contact.Name, () =>
                [
                    // A list of every call says what kind each one was.
                    .. direction is null ? [new MenuRow(call.Direction)] : Array.Empty<MenuRow>(),
                    new(call.Contact.CallType) { Contact = call.Contact },
                    new(call.Contact.CallId.ToString()) { Contact = call.Contact },
                    new(call.At.ToString("HH:mm")),
                    .. direction is null ? [] : DeleteRows(
                        () => _callLog.Remove(call), () => _callLog.RemoveAll(other => other.Direction == direction)),
                ])),
            })]));
    }

    private static IReadOnlyList<MenuRow> OrEmpty(IReadOnlyList<MenuRow> rows) => rows.Count > 0 ? rows : [new(MenuOption.Empty)];

    /// <summary>F4 manual, pp. 24–25: every list has these two.</summary>
    private MenuRow[] DeleteRows(Action delete, Action deleteAll) =>
    [
        new(MenuOption.Delete)
        {
            Select = () =>
            {
                delete();
                GoBack();
            },
        },
        new(MenuOption.DeleteAll)
        {
            Select = () =>
            {
                deleteAll();
                GoBack();
            },
        },
    ];

    /// <summary>Who can get a message: one radio or a group (F4 manual, p. 24; HP78X manual 7.1).</summary>
    private MenuScreen RecipientScreen(object title, Action<Contact> choose) => new(title, () => OrEmpty([.. Configuration.Contacts
        .Where(contact => contact.CallType != CallType.All)
        .OrderBy(contact => contact.Name, StringComparer.CurrentCultureIgnoreCase)
        .Select(contact => new MenuRow(contact.Name) { Select = () => choose(contact) })]))
    {
        IsSearchable = true,
    };

    private void OpenTextEditor(Contact contact)
    {
        MenuScreen? screen = null;
        screen = new(contact.Name, () =>
            [new(MenuOption.Send) { Select = () =>
            {
                if (screen!.Search.Length > 0)
                {
                    SendMessage(contact, screen.Search, status: null);
                }
            } }])
        {
            IsSearchable = true,
            Text = () => screen!.Search + "_",
        };
        Open(screen);
    }

    /// <summary>The dealer defines the status messages (F4 manual, p. 23).</summary>
    private MenuScreen StatusScreen(MenuItem item) => new(item, () => OrEmpty([.. (Configuration.Tetra?.StatusMessages ?? []).Select(status =>
        new MenuRow(status.Name) { Select = () => Open(RecipientScreen(status.Name, contact => SendMessage(contact, status.Name, status.Number))) })]));

    private MenuScreen MessageListScreen(MenuItem item, List<RadioMessage> messages) => new(item, () => OrEmpty([.. messages.Select(message =>
        new MenuRow(LabelOf(message)) { Select = () => OpenMessage(message, messages) })]));

    private static string LabelOf(RadioMessage message) => (message.IsRead ? "" : "● ") + message.Contact.Name;

    private void OpenMessage(RadioMessage message, List<RadioMessage> messages)
    {
        message.IsRead = true;
        Open(new(message.Group is { } group ? $"{message.Contact.Name}, {group.Name}" : message.Contact.Name, () =>
        [
            .. messages == _inbox ? [new MenuRow(MenuOption.Reply) { Select = () => OpenTextEditor(message.Contact) }] : Array.Empty<MenuRow>(),
            .. DeleteRows(() => messages.Remove(message), messages.Clear),
        ])
        {
            Text = () => TextOf(message),
        });
    }

    /// <summary>HP78X manual 7.2 and 7.3: the messages with one contact are together. "Delete All" removes all of them.</summary>
    private MenuScreen ConversationsScreen(MenuItem item) => new(item, () => OrEmpty([.. _inbox.Concat(_outbox)
        .OrderByDescending(message => message.At)
        .GroupBy(message => (message.Contact.CallType, message.Contact.CallId))
        .Select(messages => messages.FirstOrDefault(message => !message.IsRead) ?? messages.First())
        .Select(message => new MenuRow(LabelOf(message)) { Select = () => OpenConversation(message.Contact) })]));

    private void OpenConversation(Contact contact)
    {
        foreach (var message in _inbox.Where(message => IsSame(message.Contact, contact)))
        {
            message.IsRead = true;
        }
        Open(new(contact.Name, () =>
        [
            new(MenuOption.Reply) { Select = () => OpenTextEditor(contact) },
            .. DeleteRows(
                () => RemoveNewest(contact),
                () =>
                {
                    _inbox.RemoveAll(message => IsSame(message.Contact, contact));
                    _outbox.RemoveAll(message => IsSame(message.Contact, contact));
                }),
        ])
        {
            Text = () => string.Join("\n", ConversationWith(contact).Select(message =>
                (_outbox.Contains(message) ? "→ " : "← ") + TextOf(message))),
        });
    }

    private IEnumerable<RadioMessage> ConversationWith(Contact contact) =>
        _inbox.Concat(_outbox).Where(message => IsSame(message.Contact, contact)).OrderByDescending(message => message.At);

    private void RemoveNewest(Contact contact)
    {
        if (ConversationWith(contact).FirstOrDefault() is { } message)
        {
            _inbox.Remove(message);
            _outbox.Remove(message);
        }
    }
}

/// <summary>A message in the memory of a radio. Two equal messages are still two, so this is a class.</summary>
/// <param name="contact">Who sent it, or who gets it.</param>
/// <param name="status">The number of a status message, or null for a text.</param>
public sealed class RadioMessage(Contact contact, string text, int? status, DateTimeOffset at)
{
    public Contact Contact => contact;

    public string Text => text;

    public int? Status => status;

    public DateTimeOffset At => at;

    /// <summary>The group that a received message was for, or null.</summary>
    public Contact? Group { get; init; }

    public bool IsRead { get; internal set; }
}

public enum CallDirection { Dialed, Received, Missed }

public sealed class LoggedCall(CallDirection direction, Contact contact, DateTimeOffset at)
{
    public CallDirection Direction => direction;

    public Contact Contact => contact;

    public DateTimeOffset At => at;
}
