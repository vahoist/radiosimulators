using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Radios;

/// <summary>What the home screen of the R7 can do: the signal value and the notifications.</summary>
public sealed partial class Radio
{
    /// <summary>R7 guide 44.1</summary>
    public static readonly TimeSpan SignalKeysTime = TimeSpan.FromSeconds(5);

    /// <summary>R7 guide 44.1: Left three times, and then Right three times.</summary>
    private static readonly RadioKey[] SignalKeys =
        [RadioKey.Left, RadioKey.Left, RadioKey.Left, RadioKey.Right, RadioKey.Right, RadioKey.Right];

    /// <summary>The newest keys of the home screen, with their times.</summary>
    private readonly List<(RadioKey Key, long At)> _homeKeys = [];

    // The newest one comes first.
    private readonly List<Notification> _notifications = [];

    /// <summary>The strength of the signal on the receive frequency in dBm, or null when there is none.</summary>
    public int? SignalDbm { get; private set; }

    /// <summary>The home screen shows the signal value.</summary>
    public bool IsShowingSignal { get; private set; }

    /// <summary>What the user hasn't looked at yet, the newest first (R7 guide 8.3). Empty for a radio without this list.</summary>
    public IReadOnlyList<Notification> Notifications => _notifications;

    /// <summary>The user has selected the notification widget with Down, so Menu/OK opens it (R7 guide 10.4).</summary>
    public bool IsNotificationSelected { get; private set; }

    /// <summary>Tells the radio how strong the signal on its frequency is.</summary>
    /// <param name="dbm">Null when there is no signal.</param>
    public void SetSignal(int? dbm)
    {
        if (dbm != SignalDbm)
        {
            SignalDbm = dbm;
            OnChanged();
        }
    }

    /// <summary>
    /// The guide doesn't say how the value goes away. Here Back, End or the same keys again hide it, and so does switching
    /// the radio off.
    /// </summary>
    private void FollowSignalKeys(RadioKey key)
    {
        if (!Model.Has(Shortcut.SignalValue))
        {
            return;
        }
        if (key is RadioKey.Back or RadioKey.End)
        {
            IsShowingSignal = false;
        }
        _homeKeys.Add((key, _clock.GetTimestamp()));
        if (_homeKeys.Count > SignalKeys.Length)
        {
            _homeKeys.RemoveAt(0);
        }
        if (_homeKeys.Select(item => item.Key).SequenceEqual(SignalKeys) && _clock.GetElapsedTime(_homeKeys[0].At) <= SignalKeysTime)
        {
            IsShowingSignal = !IsShowingSignal;
            _homeKeys.Clear();
        }
    }

    /// <summary>R7 guide 10.4</summary>
    /// <returns>Whether the key belonged to the notifications.</returns>
    private bool PressNotificationKey(RadioKey key)
    {
        var wasSelected = IsNotificationSelected;
        IsNotificationSelected = key == RadioKey.Down && _notifications.Count > 0;
        if (!wasSelected || key is not (RadioKey.MenuOk or RadioKey.Back))
        {
            return IsNotificationSelected;
        }
        if (key == RadioKey.MenuOk)
        {
            Open(_notifications.Count == 1 ? DetailScreen(_notifications[0]) : new(MenuOption.Notifications, () => OrEmpty([.. _notifications.Select(item =>
                new MenuRow(item.Caller.Name) { Contact = item.Caller, Select = () => Open(DetailScreen(item)) })])));
        }
        return true;
    }

    /// <summary>The notification leaves the home screen as soon as the user reads it. That moment is our choice.</summary>
    private MenuScreen DetailScreen(Notification item)
    {
        _notifications.Remove(item);
        return new(item.Kind, () =>
        [
            new(item.Caller.Name) { Contact = item.Caller },
            new(item.Caller.CallId.ToString()) { Contact = item.Caller },
            new(item.At.ToString("HH:mm")),
        ]);
    }

    private void Notify(NotificationKind kind, Contact caller)
    {
        if (Model.Has(Shortcut.Notifications))
        {
            _notifications.Insert(0, new(kind, caller, _clock.GetLocalNow()));
            RemoveAfter(_notifications, MaxLoggedCalls);
        }
    }

    private void LeaveHomeScreen()
    {
        IsNotificationSelected = false;
        _homeKeys.Clear();
    }
}

/// <summary>Only the kinds that the simulator has. The real R7 has more (R7 guide 8.3.1).</summary>
public enum NotificationKind { MissedCall, Emergency }

/// <summary>Two equal notifications are still two, so this is a class.</summary>
public sealed class Notification(NotificationKind kind, Contact caller, DateTimeOffset at)
{
    public NotificationKind Kind => kind;

    public Contact Caller => caller;

    public DateTimeOffset At => at;
}
