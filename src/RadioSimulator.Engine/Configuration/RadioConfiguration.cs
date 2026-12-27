namespace RadioSimulator.Engine.Configuration;

// Section numbers in this folder refer to the CPS 2.0 Online Help, MN006055A01-AB (July 2019).

/// <summary>The settings that a student writes to one radio.</summary>
public sealed record RadioConfiguration(
    GeneralSettings General,
    ButtonSettings Buttons,
    MenuSettings Menu,
    IReadOnlyList<Contact> Contacts,
    IReadOnlyList<RxGroupList> RxGroupLists,
    IReadOnlyList<ScanList> ScanLists,
    IReadOnlyList<Zone> Zones)
{
    /// <summary>The version of the file format that this program reads.</summary>
    public const int FormatVersion = 1;
}

/// <param name="RadioId">2.4.1.3</param>
/// <param name="RadioAlias">2.4.1.2</param>
/// <param name="Language">The language of the radio's announcements and display.</param>
/// <param name="Password">2.4.15. Null when the radio has no password.</param>
/// <param name="AllTonesEnabled">2.4.11.1</param>
/// <param name="TalkPermitTone">2.4.11.8</param>
public sealed record GeneralSettings(
    int RadioId,
    string RadioAlias,
    RadioLanguage Language,
    string? Password,
    bool AllTonesEnabled,
    TalkPermitTone TalkPermitTone,
    bool VoiceAnnouncementEnabled);

public enum RadioLanguage { En, Ru, Uk }

public enum TalkPermitTone { None, Analog, Digital, AnalogAndDigital }

/// <param name="LongPress">2.6.1.3</param>
/// <param name="EmergencyShortPress">2.6.1.2</param>
/// <param name="Functions">2.6.2. Buttons that the file doesn't mention are unassigned.</param>
public sealed record ButtonSettings(
    TimeSpan LongPress,
    TimeSpan EmergencyShortPress,
    IReadOnlyDictionary<ProgrammableButton, ButtonFunctions> Functions);

public enum ProgrammableButton { Side1, Side2, Side3, Emergency, P1, P2 }

public sealed record ButtonFunctions(ButtonFunction ShortPress, ButtonFunction LongPress);

/// <summary>The button functions of section 2.6.2.1 that the simulator supports.</summary>
public enum ButtonFunction
{
    Unassigned,
    AllAlertTones,
    BatteryIndicator,
    ChannelAnnouncement,
    Contacts,
    EmergencyOff,
    EmergencyOn,
    HighLowPower,
    KeypadLock,
    Monitor,
    RepeaterTalkaround,
    Scan,
    TightNormalSquelch,
    VoiceAnnouncement,
    ZoneSelection,
    ZoneToggle,
}

/// <param name="HangTime">2.9.1.2. Null means that the menu never closes by itself.</param>
public sealed record MenuSettings(TimeSpan? HangTime, IReadOnlyList<MenuFeature> Items);

/// <summary>The parts of the menu that a configuration can hide.</summary>
public enum MenuFeature { Zone, Contacts, Scan, Utilities }

/// <param name="CallType">2.42.5.1</param>
/// <param name="CallId">2.42.5.3</param>
public sealed record Contact(string Name, CallType CallType, int CallId)
{
    /// <summary>The fixed ID of an All Call (2.42.5.3).</summary>
    public const int AllCallId = 16777215;
}

public enum CallType { Group, Private, All }

/// <summary>The groups that a channel listens to, besides its own contact (2.43).</summary>
public sealed record RxGroupList(string Name, IReadOnlyList<string> Contacts);

/// <summary>The channels that a radio scans (2.49).</summary>
/// <param name="HangTime">2.49.1.1 and 2.49.1.2</param>
public sealed record ScanList(string Name, TimeSpan HangTime, IReadOnlyList<ScanMember> Channels);

public sealed record ScanMember(string Zone, string Channel);

/// <summary>The channels that the channel knob selects, in knob order.</summary>
public sealed record Zone(string Name, IReadOnlyList<Channel> Channels);

/// <param name="RxFrequencyMhz">2.46.3.1</param>
/// <param name="TxFrequencyMhz">2.46.3.24</param>
/// <param name="RxOnly">2.46.1.39</param>
/// <param name="AllowTalkaround">2.46.1.22</param>
/// <param name="Power">2.46.3.36</param>
/// <param name="TimeOutTimer">2.46.3.37. Null means that the radio can transmit without a limit.</param>
/// <param name="RekeyDelay">2.46.3.38</param>
/// <param name="AdmitCriteria">2.46.3.39</param>
/// <param name="Digital">The digital settings, or null on an analogue channel.</param>
/// <param name="Analog">The analogue settings, or null on a digital channel.</param>
public sealed record Channel(
    string Name,
    decimal RxFrequencyMhz,
    decimal TxFrequencyMhz,
    bool RxOnly,
    bool AllowTalkaround,
    PowerLevel Power,
    TimeSpan? TimeOutTimer,
    TimeSpan RekeyDelay,
    AdmitCriteria AdmitCriteria,
    string? ScanList,
    DigitalSettings? Digital,
    AnalogSettings? Analog);

public enum ChannelType { Analog, Digital }

public enum PowerLevel { Low, High }

public enum AdmitCriteria { Always, ChannelFree, ColorCodeFree, CorrectPl }

/// <param name="ColorCode">2.46.1.8</param>
/// <param name="TimeSlot">2.46.1.47</param>
/// <param name="Contact">2.46.3.46. Null stops PTT from starting a call.</param>
/// <param name="RxGroupList">2.46.3.18</param>
public sealed record DigitalSettings(int ColorCode, int TimeSlot, string? Contact, string? RxGroupList);

/// <param name="BandwidthKhz">2.46.1.4</param>
/// <param name="Squelch">2.46.1.14</param>
/// <param name="RxTplHz">2.46.3.2 and 2.46.3.6. Null means that the radio hears every signal (CSQ).</param>
/// <param name="TxTplHz">The tone that the radio sends with its voice, or null.</param>
public sealed record AnalogSettings(decimal BandwidthKhz, Squelch Squelch, decimal? RxTplHz, decimal? TxTplHz);

public enum Squelch { Normal, Tight }
