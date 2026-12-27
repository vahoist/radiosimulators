using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Models;

/// <summary>
/// What one radio model has and how it shows its state. Every rule names the manual that it comes from,
/// so that a trainer can check it.
/// </summary>
/// <param name="Display">Null when the model has no display.</param>
/// <param name="PowerKey">Null when the volume knob switches the radio on and off.</param>
/// <param name="PasswordEntry">Null when the model has no power-on password.</param>
/// <param name="Menu">Empty when the model has no menu.</param>
/// <param name="Shortcuts">What the number keys do besides entering text.</param>
public sealed record RadioModel(
    string Name,
    Maker Maker,
    Technology Technology,
    IReadOnlyList<Manual> Manuals,
    Display? Display,
    IReadOnlyList<Control> Controls,
    IReadOnlyList<SupportedFunction> Functions,
    ChannelLimits Limits,
    IReadOnlyList<FrequencyBand> Bands,
    PowerKey? PowerKey,
    PasswordEntry? PasswordEntry,
    IReadOnlyList<LedRule> Led,
    IReadOnlyList<MenuEntry> Menu,
    IReadOnlyList<KeypadShortcut> Shortcuts)
{
    /// <summary>The version of the file format that this program reads.</summary>
    public const int FormatVersion = 1;

    public bool Has(Shortcut shortcut) => Shortcuts.Any(item => item.Shortcut == shortcut);

    public bool Has(ControlKind control) => Controls.Any(item => item.Kind == control);

    /// <summary>How the LED shows a state, or null when this model's manuals don't list the state.</summary>
    public LedRule? LedFor(LedState state) => Led.FirstOrDefault(rule => rule.State == state);
}

public enum Maker { Motorola, Hytera }

public enum Technology
{
    /// <summary>DMR and analogue channels.</summary>
    Dmr,

    Tetra,
}

/// <param name="Id">The short name that <see cref="Source.Manual"/> refers to.</param>
/// <param name="Link">Where the manual can be read.</param>
public sealed record Manual(string Id, string Title, string Link);

/// <summary>Where a rule comes from.</summary>
public sealed record Source(string Manual, string Section);

public sealed record Display(int WidthPixels, int HeightPixels, Source Source);

/// <param name="Label">The name that the model's manual gives to this control, when it differs from the usual one.</param>
public sealed record Control(ControlKind Kind, string? Label, Source Source);

public enum ControlKind
{
    VolumeKnob,
    ChannelKnob,

    /// <summary>One knob for the volume and, after a press, for the channel.</summary>
    SmartKnob,

    Ptt,
    Side1,
    Side2,
    Side3,
    Emergency,
    P1,
    P2,
    MenuKeys,

    /// <summary>The Up key of the menu, when it can also be programmed.</summary>
    Up,

    /// <summary>The Down key of the menu, when it can also be programmed.</summary>
    Down,

    Keypad,
}

public sealed record SupportedFunction(ButtonFunction Function, Source Source);

/// <param name="Zones">How many zones the user can select.</param>
/// <param name="ChannelsPerZone">For a knob without a display, the number of its positions.</param>
public sealed record ChannelLimits(Limit Channels, Limit Zones, Limit ChannelsPerZone);

public sealed record Limit(int Count, Source Source);

/// <summary>One radio works in only one of its model's bands.</summary>
public sealed record FrequencyBand(
    decimal MinMhz, decimal MaxMhz, decimal LowPowerWatts, decimal HighPowerWatts,
    IReadOnlyList<decimal> ChannelSpacingsKhz, Source Source);

/// <summary>The key that switches the radio on and off when it is held.</summary>
public sealed record PowerKey(ControlKind Control, Source Source);

public sealed record PasswordEntry(PasswordMethod Method, AfterWrongPasswords AfterWrongPasswords, Source Source);

public enum PasswordMethod
{
    /// <summary>The channel knob gives the first digit, and side buttons 1–3 give the other three.</summary>
    KnobAndSideButtons,

    Keypad,
}

/// <summary>What unlocks the radio after too many wrong passwords.</summary>
public enum AfterWrongPasswords
{
    /// <summary>The radio unlocks by itself after a time.</summary>
    Wait,

    /// <summary>The dealer resets the radio. In the simulator, new settings do that.</summary>
    Reprogram,

    /// <summary>The PUK, and then a new password.</summary>
    Puk,
}

public sealed record LedRule(LedState State, LedColor Color, LedPattern Pattern, Source Source);

/// <summary>What the LED can tell the user.</summary>
public enum LedState
{
    PoweringUp,
    Transmitting,
    SendingAlertOrEmergency,
    BatteryHigh,
    BatteryFair,
    BatteryLow,
    ReceivingCall,
    ChannelActivity,
    ReceivingEncryptedCall,
    Monitoring,
    BluetoothDiscoverable,
    Scanning,
    CallAlertUnanswered,
    SearchingSite,
    GroupCallAlertUnanswered,
    Locked,
    SelfTestFailed,
    ReceivingEmergency,
    TransmittingOnLowBattery,
    OutOfRange,
    MuteMode,
    WrongPassword,
    BatteryMismatch,
    FlexibleReceiveList,

    /// <summary>A call has just ended, and PTT still answers it.</summary>
    CallHangTime,

    /// <summary>Nobody talks on the frequency of DMO.</summary>
    DirectModeFree,

    /// <summary>In TMO, no base station answers.</summary>
    OutOfService,

    /// <summary>The user can't talk in the selected talk group.</summary>
    TransmitProhibited,

    /// <summary>The battery is nearly empty. No key is needed to see it.</summary>
    BatteryWarning,
}

public enum LedColor { Green, Yellow, Orange, Red }

public enum LedPattern { Solid, Blinking, SlowBlinking, FastBlinking, DoubleBlinking }

public sealed record MenuEntry(MenuItem Item, IReadOnlyList<MenuEntry> Items, Source Source);

/// <summary>What a menu can contain. Items that the simulator doesn't support yet are left out.</summary>
public enum MenuItem
{
    Zone,
    Contacts,
    Scan,

    /// <summary>The setting that switches the scan on and off.</summary>
    ScanState,

    Utilities,
    RadioSettings,
    Talkaround,
    TonesAlerts,
    AllTones,
    TalkPermit,
    KeypadTone,
    PowerUpTone,
    Power,
    Display,
    MenuTimer,
    Squelch,
    KeypadLock,
    Languages,
    LedIndicator,
    VoiceAnnouncement,
    RadioInfo,
    BatteryInfo,
    MyId,
    Settings,
    BasicSettings,
    CallSettings,
    DeviceInformation,
    NightMode,

    /// <summary>TMO or DMO.</summary>
    Mode,

    Options,
    Others,
    Messages,
    NewMessage,
    StatusMessage,
    UserMessage,
    Inbox,
    Outbox,

    /// <summary>The sent and received messages, together for each contact.</summary>
    Conversations,

    /// <summary>All calls, or a menu with the three lists below.</summary>
    CallLog,

    DialedCalls,
    ReceivedCalls,
    MissedCalls,
}

public sealed record KeypadShortcut(Shortcut Shortcut, Source Source);

public enum Shortcut
{
    /// <summary>The main menu is a grid of icons, and each number key opens one of them.</summary>
    IconNumbers,

    /// <summary>A number and Menu/OK on the home screen select the channel with this number.</summary>
    DirectChannelDial,

    /// <summary>PTT calls the radio whose number is typed on the home screen.</summary>
    IndividualDial,
}
