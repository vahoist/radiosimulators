using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Radios;

/// <summary>The keys of the keypad.</summary>
public enum RadioKey
{
    Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9,
    Star,
    Hash,
    MenuOk,
    Back,
    Up,
    Down,
    Left,
    Right,

    /// <summary>The red key of a radio that has its own.</summary>
    End,
}

/// <summary>What the menu shows now.</summary>
/// <param name="Title">Null in the main menu. Otherwise see <see cref="MenuRow.Label"/>.</param>
/// <param name="Search">The letters that the user has typed to find a name.</param>
/// <param name="Text">A message above the rows, or null.</param>
public sealed record MenuView(object? Title, IReadOnlyList<MenuRow> Rows, int SelectedIndex, string Search, string? Text = null);

/// <param name="Label">
/// A text from the configuration, or a value that the display names in the radio's language: an enum, or a time.
/// </param>
/// <param name="IsChecked">The display shows ✓ next to the row.</param>
public sealed record MenuRow(object Label, bool IsChecked = false)
{
    /// <summary>What Menu/OK does, or null when it does nothing.</summary>
    internal Action? Select { get; init; }

    /// <summary>PTT calls this contact while the row is marked.</summary>
    internal Contact? Contact { get; init; }
}

/// <summary>Rows that no menu item or configured name describes.</summary>
public enum MenuOption { Enabled, TurnOn, TurnOff, NeverCloses, SetDefault, Send, Reply, Delete, DeleteAll, Empty, Notifications }

/// <summary>A message that the display shows for a short time.</summary>
/// <param name="Name">The name in the message, such as the selected zone.</param>
public sealed record Notice(NoticeKind Kind, string? Name = null);

public enum NoticeKind { ZoneSelected, ScanOn, ScanOff, WrongPassword, CallEnded, KeypadLocked, MessageSent, MessageNotSent, NewMessage }
