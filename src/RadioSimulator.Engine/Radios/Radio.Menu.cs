using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Radios;

/// <summary>The menu and the keypad of a radio with a display.</summary>
public sealed partial class Radio
{
    /// <summary>The number of icons in a row of the main menu. It is ours: the R7 guide only says up to nine on a page.</summary>
    public const int IconColumns = 3;

    /// <summary>The manuals don't say how long a message stays, so this time is ours.</summary>
    public static readonly TimeSpan NoticeTime = TimeSpan.FromSeconds(2);

    /// <summary>A second press of the same key within this time changes the letter. The time is ours.</summary>
    public static readonly TimeSpan LetterTime = TimeSpan.FromSeconds(1.5);

    /// <summary>A channel number that the user doesn't finish disappears after this time, which is ours.</summary>
    public static readonly TimeSpan DialTime = TimeSpan.FromSeconds(5);

    /// <summary>CPS 2.9.1.2. The user can choose any of them in the menu. Null means that the menu stays open.</summary>
    private static readonly IReadOnlyList<TimeSpan?> MenuTimes =
        [.. new[] { 5, 10, 15, 20, 25, 30, 60, 120 }.Select(seconds => (TimeSpan?)TimeSpan.FromSeconds(seconds)), null];

    /// <summary>Keypad guide, p. 11. The display language doesn't change the letters here.</summary>
    private static readonly IReadOnlyList<string> KeyLetters =
        ["0", "1.,?!@&'%-:*#", "ABC2", "DEF3", "GHI4", "JKL5", "MNO6", "PQRS7", "TUV8", "WXYZ9"];

    /// <summary>The open screens. The last one is visible.</summary>
    private readonly List<MenuScreen> _screens = [];

    private readonly HashSet<RadioKey> _pressedKeys = [];
    private TimeSpan? _menuHangTime;
    private ITimer? _noticeTimer;
    private ITimer? _dialTimer;
    private ITimer? _backTimer;
    private RadioKey? _lastKey;
    private long _lastKeyAt;

    public RadioLanguage Language { get; private set; }

    public bool IsKeypadLocked { get; private set; }

    /// <summary>The dark look of the display (HP78X and HM78X manuals 8.1.1; F4 manual, p. 27). How a new radio starts is our own choice.</summary>
    public bool IsNightModeOn { get; private set; }

    public bool IsLedOn { get; private set; } = true;

    public bool IsTalkPermitToneOn { get; private set; } = true;

    public bool IsKeypadToneOn { get; private set; } = true;

    public bool IsPowerUpToneOn { get; private set; } = true;

    /// <summary>The message that the display shows now, or null.</summary>
    public Notice? Notice { get; private set; }

    /// <summary>The number of a channel or a radio that the user is typing on the home screen.</summary>
    public string DialedNumber { get; private set; } = "";

    /// <summary>The open menu, or null.</summary>
    public MenuView? Menu
    {
        get
        {
            if (_screens.LastOrDefault() is not { } screen)
            {
                return null;
            }
            var rows = screen.Rows();
            return new(screen.Title, rows, Math.Min(screen.SelectedIndex, Math.Max(0, rows.Count - 1)), screen.Text is null ? screen.Search : "", screen.Text?.Invoke());
        }
    }

    /// <summary>The main menu without the parts that the configuration hides (CPS 2.9).</summary>
    private IReadOnlyList<MenuEntry> VisibleMenu => [.. Model.Menu.Where(entry =>
        !Enum.TryParse<MenuFeature>(entry.Item.ToString(), out var feature) || Configuration.Menu.Items.Contains(feature))];

    private Contact? SelectedContact => Menu is { } menu ? menu.Rows.ElementAtOrDefault(menu.SelectedIndex)?.Contact : null;

    public void PressKey(RadioKey key)
    {
        var control = key <= RadioKey.Hash ? ControlKind.Keypad : ControlKind.MenuKeys;
        if (!Model.Has(control))
        {
            throw new ArgumentException($"The {Model.Name} has no {control}.", nameof(key));
        }
        if (!_pressedKeys.Add(key) || !(IsReady || IsEnteringCode))
        {
            return;
        }

        if (IsKeypadToneOn)
        {
            Sound(RadioTone.Key);
        }
        if (IsKeypadLocked)
        {
            PressLockedKey(key);
        }
        else if (IsEnteringCode)
        {
            EnterPasswordKey(key);
        }
        else if (State == RadioState.Menu)
        {
            PressMenuKey(key);
        }
        else if (ButtonOf(key) is { } button)
        {
            PressProgrammableButton(button);
        }
        else if (State == RadioState.SendingEmergency && key == RadioKey.End && Model.Has(ControlKind.EndKey))
        {
            // F4 manual, p. 22. The End key on the microphone of the HM785 doesn't do this (HM78X manual 8.15.3).
            _machine.Fire(Trigger.StopEmergency);
        }
        else if (State == RadioState.Idle)
        {
            PressHomeKey(key);
        }
        OnChanged();
    }

    public void ReleaseKey(RadioKey key)
    {
        _pressedKeys.Remove(key);
        if (ButtonOf(key) is { } button)
        {
            ReleaseProgrammableButton(button);
            OnChanged();
        }
        if (key == RadioKey.Back)
        {
            _backTimer?.Dispose();
        }
    }

    /// <summary>On some radios, the arrow keys do what is programmed when no menu is open.</summary>
    private ControlKind? ButtonOf(RadioKey key) => key switch
    {
        RadioKey.Up when Model.Has(ControlKind.Up) => ControlKind.Up,
        RadioKey.Down when Model.Has(ControlKind.Down) => ControlKind.Down,
        RadioKey.Left when Model.Has(ControlKind.Left) => ControlKind.Left,
        RadioKey.Right when Model.Has(ControlKind.Right) => ControlKind.Right,
        _ => null,
    };

    /// <summary>Menu/OK and then * unlock the keypad (R7 guide 11.7).</summary>
    private void PressLockedKey(RadioKey key)
    {
        if (key == RadioKey.Star && _lastKey == RadioKey.MenuOk)
        {
            IsKeypadLocked = false;
            Notice = null;
        }
        else
        {
            Show(NoticeKind.KeypadLocked);
        }
        _lastKey = key;
    }

    private void SwitchKeypadLock()
    {
        IsKeypadLocked = !IsKeypadLocked;
        _lastKey = null;
        CloseMenu();
        if (IsKeypadLocked)
        {
            Show(NoticeKind.KeypadLocked);
        }
        else
        {
            Notice = null;
        }
    }

    /// <summary>Keypad guide, pp. 91–92; R7 guide 11.11.1</summary>
    private void EnterPasswordKey(RadioKey key)
    {
        if (Model.PasswordEntry?.Method != PasswordMethod.Keypad)
        {
            return;
        }
        if (key <= RadioKey.Digit9)
        {
            Notice = null;
            _enteredPassword += (int)key;
            if (_enteredPassword.Length == (State == RadioState.EnteringPuk ? Configuration.Tetra!.Puk.Length : 4))
            {
                CheckPassword();
            }
        }
        else if (key == RadioKey.Star && _enteredPassword.Length > 0)
        {
            _enteredPassword = _enteredPassword[..^1];
        }
    }

    private void PressHomeKey(RadioKey key)
    {
        if (OfferedPosition is not null)
        {
            PressKeyWhileChoosing(key);
        }
        else if (key is (RadioKey.Up or RadioKey.Down) && Model.Has(ControlKind.ChannelKeys))
        {
            // Mobile guide, Table 6
            StepChannel(key == RadioKey.Up ? 1 : -1);
        }
        else if (key <= RadioKey.Digit9 && DialedNumber.Length < MaxDialedDigits)
        {
            Dial(DialedNumber + (int)key);
        }
        else if (DialedNumber.Length > 0 && key is (RadioKey.Star or RadioKey.Back))
        {
            Dial(DialedNumber[..^1]);
        }
        else if (key == RadioKey.End)
        {
            Dial("");
        }
        else if (key == RadioKey.MenuOk && Model.Has(Shortcut.DirectChannelDial) && DialedNumber.Length > 0)
        {
            // R7 guide 10.3.4
            var position = int.Parse(DialedNumber);
            Dial("");
            var exists = position >= 1 && position <= Zone.Channels.Count;
            Confirm(exists);
            if (exists)
            {
                TurnChannelKnob(position);
            }
        }
        else if (key == RadioKey.MenuOk)
        {
            OpenMenu();
        }
    }

    /// <summary>Mobile guide 9.3</summary>
    private void PressKeyWhileChoosing(RadioKey key)
    {
        switch (key)
        {
            case RadioKey.Up or RadioKey.Down:
                OfferChannel(key == RadioKey.Up ? 1 : -1);
                break;
            case RadioKey.MenuOk:
                SelectOfferedChannel();
                break;
            case RadioKey.Back or RadioKey.End:
                StopSmartKnobTime();
                break;
        }
    }

    /// <summary>The longest channel number, or the longest number of a radio.</summary>
    private int MaxDialedDigits => Model.Has(Shortcut.DirectChannelDial) ? 4 : Model.Has(Shortcut.IndividualDial) ? 8 : 0;

    private void Dial(string number)
    {
        _dialTimer?.Dispose();
        DialedNumber = number;
        if (number.Length > 0)
        {
            _dialTimer = _clock.CreateTimer(_ =>
            {
                DialedNumber = "";
                OnChanged();
            }, null, DialTime, Timeout.InfiniteTimeSpan);
        }
    }

    private void PressMenuKey(RadioKey key)
    {
        // The hang time starts again with each key.
        StopStateTimer();
        StartStateTimer(_menuHangTime);

        var isIconMenu = _screens.Count == 1 && _screens[0].Title is null && Model.Has(Shortcut.IconNumbers);
        switch (key)
        {
            case RadioKey.MenuOk:
                SelectRow();
                break;
            case RadioKey.Back:
                // Keypad guide, p. 10: Back goes to the previous screen, and a long press to the home screen.
                _backTimer?.Dispose();
                _backTimer = _clock.CreateTimer(
                    _ => CloseMenu(), null, Configuration.Buttons.LongPress, Timeout.InfiniteTimeSpan);
                GoBack();
                break;
            case RadioKey.End:
                CloseMenu();
                break;
            case RadioKey.Up:
                Move(isIconMenu ? -IconColumns : -1, wraps: !isIconMenu);
                break;
            case RadioKey.Down:
                Move(isIconMenu ? IconColumns : 1, wraps: !isIconMenu);
                break;
            case RadioKey.Left or RadioKey.Right:
                if (isIconMenu)
                {
                    Move(key == RadioKey.Left ? -1 : 1, wraps: true);
                }
                break;
            case >= RadioKey.Digit1 and <= RadioKey.Digit9 when isIconMenu:
                // R7 guide, chapter 9: each icon has its number.
                if ((int)key <= Menu!.Rows.Count)
                {
                    _screens[0].SelectedIndex = (int)key - 1;
                    SelectRow();
                }
                break;
            default:
                if (_screens[^1].IsSearchable)
                {
                    TypeSearch(key);
                }
                break;
        }
        _lastKey = key;
        _lastKeyAt = _clock.GetTimestamp();
    }

    private void Move(int step, bool wraps)
    {
        var menu = Menu!;
        var target = menu.SelectedIndex + step;
        if (menu.Rows.Count > 0 && (wraps || (target >= 0 && target < menu.Rows.Count)))
        {
            _screens[^1].SelectedIndex = (target + menu.Rows.Count) % menu.Rows.Count;
        }
    }

    private void SelectRow() => Menu!.Rows.ElementAtOrDefault(Menu!.SelectedIndex)?.Select?.Invoke();

    private void GoBack()
    {
        _screens.RemoveAt(_screens.Count - 1);
        if (_screens.Count == 0)
        {
            CloseMenu();
        }
    }

    /// <summary>The first name that starts with the typed letters is marked (Keypad guide, pp. 22–23 and 50).</summary>
    private void TypeSearch(RadioKey key)
    {
        var screen = _screens[^1];
        if (key == RadioKey.Star)
        {
            screen.Search = screen.Search.Length == 0 ? "" : screen.Search[..^1];
        }
        else if (screen.Search.Length == MaxMessageLength)
        {
            Confirm(false);
        }
        else if (key == RadioKey.Hash)
        {
            screen.Search += ' ';
        }
        else
        {
            var letters = KeyLetters[(int)key];
            var isSameLetter = _lastKey == key && screen.Search.Length > 0 && _clock.GetElapsedTime(_lastKeyAt) < LetterTime;
            screen.Search = isSameLetter
                ? screen.Search[..^1] + letters[(letters.IndexOf(screen.Search[^1]) + 1) % letters.Length]
                : screen.Search + letters[0];
        }

        var rows = screen.Rows();
        var found = rows.ToList().FindIndex(row =>
            row.Label is string name && name.StartsWith(screen.Search, StringComparison.CurrentCultureIgnoreCase));
        if (found >= 0)
        {
            screen.SelectedIndex = found;
        }
    }

    /// <summary>A programmed button opens a part of the menu directly.</summary>
    private void OpenFeature(MenuItem item)
    {
        if (VisibleMenu.FirstOrDefault(entry => entry.Item == item) is { } entry)
        {
            _screens.Clear();
            Open(ScreenOf(entry));
        }
        else
        {
            Confirm(false);
        }
    }

    private void Open(MenuScreen screen)
    {
        Dial("");
        Notice = null;
        // A screen that is open already stays under the new one.
        _screens.Add(screen);
        _lastKey = null;
        _machine.Fire(Trigger.OpenMenu);
        if (State != RadioState.Menu)
        {
            _screens.Clear();
        }
    }

    private MenuScreen MainMenu() => new(null, () => [.. VisibleMenu.Select(RowOf)]);

    private MenuRow RowOf(MenuEntry entry) => entry.Item switch
    {
        // R7 guide 11.3: these settings show their ✓ in the list.
        MenuItem.AllTones => Toggle(entry.Item, AreTonesOn, () => AreTonesOn = !AreTonesOn),
        MenuItem.TalkPermit => Toggle(entry.Item, IsTalkPermitToneOn, () => IsTalkPermitToneOn = !IsTalkPermitToneOn),
        MenuItem.KeypadTone => Toggle(entry.Item, IsKeypadToneOn, () => IsKeypadToneOn = !IsKeypadToneOn),
        MenuItem.PowerUpTone => Toggle(entry.Item, IsPowerUpToneOn, () => IsPowerUpToneOn = !IsPowerUpToneOn),
        MenuItem.NightMode => Toggle(entry.Item, IsNightModeOn, () => IsNightModeOn = !IsNightModeOn),
        MenuItem.KeypadLock => new(entry.Item) { Select = SwitchKeypadLock },
        _ => new(entry.Item) { Select = () => Open(ScreenOf(entry)) },
    };

    private static MenuRow Toggle(object label, bool isOn, Action change) => new(label, isOn) { Select = change };

    private MenuScreen ScreenOf(MenuEntry entry) => entry.Items.Count > 0
        ? new(entry.Item, () => [.. entry.Items.Select(RowOf)])
        : entry.Item switch
        {
            MenuItem.Zone => new(entry.Item, ZoneRows)
            {
                IsSearchable = true,
                SelectedIndex = Configuration.Zones.ToList().IndexOf(Zone),
            },
            MenuItem.Contacts => new(entry.Item, ContactRows) { IsSearchable = true },
            MenuItem.Scan or MenuItem.ScanState => new(entry.Item, () =>
                [new(_scanSwitchedOn ? MenuOption.TurnOff : MenuOption.TurnOn)
                {
                    Select = () =>
                    {
                        CloseMenu();
                        SwitchScan();
                    },
                }]),
            MenuItem.Talkaround => new(entry.Item, () =>
                [Toggle(MenuOption.Enabled, Channel is not null && IsTalkaround(Channel), () => Confirm(SwitchToTalkaround()))]),
            MenuItem.LedIndicator => new(entry.Item, () =>
                [Toggle(MenuOption.Enabled, IsLedOn, () => IsLedOn = !IsLedOn)]),
            MenuItem.VoiceAnnouncement => new(entry.Item, () =>
                [Toggle(MenuOption.Enabled, IsVoiceAnnouncementOn, () => IsVoiceAnnouncementOn = !IsVoiceAnnouncementOn)]),
            MenuItem.Power => new(entry.Item, PowerRows),
            MenuItem.Squelch => new(entry.Item, SquelchRows),
            MenuItem.Languages => new(entry.Item, () => [.. Enum.GetValues<RadioLanguage>().Select(language =>
                new MenuRow(language, language == Language) { Select = () => Language = language })]),
            MenuItem.MenuTimer => new(entry.Item, () => [.. MenuTimes.Select(time =>
                new MenuRow(time ?? (object)MenuOption.NeverCloses, time == _menuHangTime) { Select = () => ChangeMenuTime(time) })]),
            MenuItem.BatteryInfo => new(entry.Item, () => [new(Battery)]),
            MenuItem.NewMessage or MenuItem.UserMessage => RecipientScreen(entry.Item, OpenTextEditor),
            MenuItem.StatusMessage => StatusScreen(entry.Item),
            MenuItem.Inbox => MessageListScreen(entry.Item, _inbox),
            MenuItem.Outbox => MessageListScreen(entry.Item, _outbox),
            MenuItem.Conversations => ConversationsScreen(entry.Item),
            MenuItem.CallLog => CallLogScreen(entry.Item, null),
            MenuItem.DialedCalls => CallLogScreen(entry.Item, CallDirection.Dialed),
            MenuItem.ReceivedCalls => CallLogScreen(entry.Item, CallDirection.Received),
            MenuItem.MissedCalls => CallLogScreen(entry.Item, CallDirection.Missed),
            MenuItem.Mode => new(entry.Item, () => [.. Enum.GetValues<TetraMode>().Select(mode =>
                new MenuRow(mode, Channel?.Tetra?.Mode == mode)
                {
                    Select = () =>
                    {
                        CloseMenu();
                        Confirm(SelectMode(mode));
                    },
                })]),
            // F4 manual, p. 30: the terms are the same in every language.
            MenuItem.MyId when Configuration.Tetra is { } tetra => new(entry.Item, () =>
                [new(Configuration.General.RadioAlias), new($"ISSI {Configuration.General.RadioId}"), new($"MCC {tetra.Mcc}"), new($"MNC {tetra.Mnc}")]),
            MenuItem.MyId => new(entry.Item, () =>
                [new(Configuration.General.RadioAlias), new(Configuration.General.RadioId.ToString())]),
            _ => throw new NotSupportedException($"The menu item {entry.Item} needs its own items."),
        };

    /// <summary>Keypad guide, pp. 22–23; R7 guide 10.3</summary>
    private IReadOnlyList<MenuRow> ZoneRows() => [.. Configuration.Zones.Select((zone, index) =>
        new MenuRow(zone.Name, zone == Zone)
        {
            Select = Model.Maker == Maker.Hytera
                ? () => Open(new(zone.Name, () => ZoneContentRows(zone, index)))
                : () => ChooseZone(zone, index),
        })];

    /// <summary>
    /// HP78X manual 4.5.1: "Set Default" selects the zone, and a channel selects itself with its zone. The HM78X manual
    /// (4.3.1) doesn't name this row, so here the mobile radio has the same one.
    /// </summary>
    private IReadOnlyList<MenuRow> ZoneContentRows(Zone zone, int index) =>
    [
        .. Model.Technology == Technology.Tetra ? [] : new[] { new MenuRow(MenuOption.SetDefault) { Select = () => ChooseZone(zone, index) } },
        .. zone.Channels.Select((channel, position) => new MenuRow(channel.Name, ReferenceEquals(channel, Channel))
        {
            Select = () =>
            {
                CloseMenu();
                SelectZone(index);
                TurnChannelKnob(position + 1);
            },
        }),
    ];

    private void ChooseZone(Zone zone, int index)
    {
        CloseMenu();
        SelectZone(index);
        Show(NoticeKind.ZoneSelected, zone.Name);
    }

    /// <summary>
    /// The contacts are in alphabetical order (Keypad guide, p. 50; R7 guide, chapter 24). The PhoneBook of a TETRA radio is
    /// for individual calls, because the knob selects the groups (PT580H manual, pp. 5–6).
    /// </summary>
    private IReadOnlyList<MenuRow> ContactRows() => [.. Configuration.Contacts
        .Where(contact => Model.Technology != Technology.Tetra || contact.CallType == CallType.Private)
        .OrderBy(contact => contact.Name, StringComparer.CurrentCultureIgnoreCase)
        .Select(contact => new MenuRow(contact.Name)
        {
            Contact = contact,
            Select = () => Open(new(contact.Name, () =>
                [new(contact.CallType) { Contact = contact }, new(contact.CallId.ToString()) { Contact = contact }])),
        })];

    /// <summary>R7 guide 11.4</summary>
    private IReadOnlyList<MenuRow> PowerRows() => Channel is null ? [] :
        [.. new[] { PowerLevel.High, PowerLevel.Low }.Select(level =>
            new MenuRow(level, PowerOf(Channel) == level) { Select = () => _changedPower[Channel] = level })];

    /// <summary>R7 guide 11.6. Only an analogue channel has squelch (CPS 2.9.8.12).</summary>
    private IReadOnlyList<MenuRow> SquelchRows() =>
        [.. Enum.GetValues<Squelch>().Select(level => new MenuRow(level, Channel?.Analog is not null && SquelchOf(Channel) == level)
        {
            Select = () =>
            {
                if (Channel?.Analog is null)
                {
                    Confirm(false);
                }
                else
                {
                    _changedSquelch[Channel] = level;
                }
            },
        })];

    private void ChangeMenuTime(TimeSpan? time)
    {
        _menuHangTime = time;
        StopStateTimer();
        StartStateTimer(time);
    }

    /// <summary>Only a radio with a display can show a message.</summary>
    private void Show(NoticeKind kind, string? name = null)
    {
        if (Model.Display is null)
        {
            return;
        }
        _noticeTimer?.Dispose();
        Notice = new(kind, name);
        _noticeTimer = _clock.CreateTimer(_ =>
        {
            Notice = null;
            OnChanged();
        }, null, NoticeTime, Timeout.InfiniteTimeSpan);
    }

    private void StopKeys()
    {
        _noticeTimer?.Dispose();
        _backTimer?.Dispose();
        Notice = null;
        Dial("");
        _pressedKeys.Clear();
        _lastKey = null;
    }

    /// <param name="rows">Reads the rows again each time, so that they always show the current settings.</param>
    private sealed class MenuScreen(object? title, Func<IReadOnlyList<MenuRow>> rows)
    {
        public object? Title => title;

        public Func<IReadOnlyList<MenuRow>> Rows => rows;

        /// <summary>The user can type letters to find a name.</summary>
        public bool IsSearchable { get; init; }

        /// <summary>A message above the rows, or null. While the user writes it, it is what the letters have typed.</summary>
        public Func<string>? Text { get; init; }

        public int SelectedIndex { get; set; }

        public string Search { get; set; } = "";
    }
}
