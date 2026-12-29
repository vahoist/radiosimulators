namespace RadioSimulator.Engine.Configuration;

// Section numbers in this folder refer to the CPS 2.0 Online Help, MN006055A01-AB (July 2019). The TETRA settings are from the
// PT580H Plus user manual and the PT580H Plus F4 owner's manual of Hytera ("F4 manual").

/// <summary>The settings that a student writes to one radio.</summary>
/// <param name="RasKeys">The keys that open repeaters with Restricted Access to System (2.10.5).</param>
/// <param name="Tetra">Null on a radio that isn't for TETRA.</param>
public sealed record RadioConfiguration(
    GeneralSettings General,
    ButtonSettings Buttons,
    MenuSettings Menu,
    PrivacySettings Privacy,
    IReadOnlyList<RasKey> RasKeys,
    IReadOnlyList<Contact> Contacts,
    IReadOnlyList<RxGroupList> RxGroupLists,
    IReadOnlyList<ScanList> ScanLists,
    IReadOnlyList<Zone> Zones,
    TetraNetwork? Tetra)
{
    /// <summary>The version of the file format that this program reads.</summary>
    public const int FormatVersion = 1;

    /// <summary>The RAS key that the radio shows to a repeater on a channel, or null.</summary>
    public string? RasKeyOf(DigitalSettings channel) => RasKeys.FirstOrDefault(key => key.Name == channel.RasKey)?.Value;
}

/// <param name="RadioId">2.4.1.3</param>
/// <param name="RadioAlias">2.4.1.2</param>
/// <param name="Language">The language of the radio's announcements and display.</param>
/// <param name="Password">2.4.15. Null when the radio has no password.</param>
/// <param name="AllTonesEnabled">2.4.11.1</param>
/// <param name="TalkPermitTone">2.4.11.8</param>
/// <param name="GroupCallHangTime">2.4.1.21. How long PTT still answers the last group call.</param>
/// <param name="PrivateCallHangTime">2.4.1.22</param>
public sealed record GeneralSettings(
    int RadioId,
    string RadioAlias,
    RadioLanguage Language,
    string? Password,
    bool AllTonesEnabled,
    TalkPermitTone TalkPermitTone,
    bool VoiceAnnouncementEnabled,
    TimeSpan GroupCallHangTime,
    TimeSpan PrivateCallHangTime);

public enum RadioLanguage { En, Ru, Uk }

public enum TalkPermitTone { None, Analog, Digital, AnalogAndDigital }

/// <param name="LongPress">2.6.1.3</param>
/// <param name="EmergencyShortPress">2.6.1.2</param>
/// <param name="Functions">2.6.2. Buttons that the file doesn't mention are unassigned.</param>
public sealed record ButtonSettings(
    TimeSpan LongPress,
    TimeSpan EmergencyShortPress,
    IReadOnlyDictionary<ProgrammableButton, ButtonFunctions> Functions);

public enum ProgrammableButton { Side1, Side2, Side3, Emergency, P1, P2, P3, P4, P5, P6, Up, Down, Left, Right }

public sealed record ButtonFunctions(ButtonFunction ShortPress, ButtonFunction LongPress);

/// <summary>
/// The button functions that the simulator supports. The names are from section 2.6.2.1. Each model file lists those that
/// its radio has.
/// </summary>
public enum ButtonFunction
{
    Unassigned,
    AllAlertTones,
    BatteryIndicator,
    ChannelAnnouncement,
    ChannelDown,
    ChannelUp,
    Contacts,
    EmergencyOff,
    EmergencyOn,
    HighLowPower,
    KeypadLock,
    Monitor,
    RepeaterTalkaround,
    Scan,

    /// <summary>Changes between TMO and DMO.</summary>
    SelectMode,

    TightNormalSquelch,
    VoiceAnnouncement,
    ZoneDown,
    ZoneSelection,
    ZoneToggle,
    ZoneUp,
}

/// <param name="HangTime">2.9.1.2. Null means that the menu never closes by itself.</param>
public sealed record MenuSettings(TimeSpan? HangTime, IReadOnlyList<MenuFeature> Items);

/// <summary>The parts of the menu that a configuration can hide.</summary>
public enum MenuFeature { Zone, Contacts, Scan, Utilities }

/// <summary>The keys that the radio scrambles its voice with (2.10.3).</summary>
/// <param name="BasicKey">2.10.3.2. Null unless the type is Basic.</param>
/// <param name="Keys">The keys of Enhanced Privacy.</param>
/// <param name="SymmetricKeys">The keys of Symmetric Privacy, which was called AES (2.10.4). They don't work with Basic Privacy (2.46.1.53).</param>
public sealed record PrivacySettings(
    PrivacyType Type, int? BasicKey, IReadOnlyList<PrivacyKey> Keys, IReadOnlyList<PrivacyKey> SymmetricKeys);

public enum PrivacyType { None, Basic, Enhanced }

/// <param name="Id">2.10.3.5 and 2.10.4.4</param>
/// <param name="Name">2.10.3.6 and 2.10.4.5</param>
/// <param name="Value">2.10.3.7, up to ten hexadecimal digits. A symmetric key has up to 64 (2.10.4.6).</param>
public sealed record PrivacyKey(int Id, string Name, string Value);

/// <param name="Name">2.10.5.5</param>
/// <param name="Value">2.10.5.6, also called the RAS ID.</param>
public sealed record RasKey(string Name, string Value)
{
    /// <summary>6 to 24 letters, digits and the signs - _ $ # (2.10.5.6 and 2.10.5.7).</summary>
    internal static bool IsValid(string value) =>
        value.Length is >= 6 and <= 24 && value.All(sign => char.IsAsciiLetterOrDigit(sign) || "-_$#".Contains(sign));
}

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

/// <summary>The channels that the channel knob selects, in knob order. On a TETRA radio, a folder with talk groups.</summary>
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
/// <param name="Tetra">The settings of a TETRA talk group, or null on a channel. A talk group of a network has no frequency, so both are 0.</param>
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
    AnalogSettings? Analog,
    TetraSettings? Tetra);

public enum ChannelType { Analog, Digital, Tetra }

public enum PowerLevel { Low, High }

public enum AdmitCriteria { Always, ChannelFree, ColorCodeFree, CorrectPl }

/// <param name="ColorCode">2.46.1.8</param>
/// <param name="TimeSlot">2.46.1.47</param>
/// <param name="Contact">2.46.3.46. Null stops PTT from starting a call.</param>
/// <param name="RxGroupList">2.46.3.18</param>
/// <param name="InCallCriteria">2.46.3.50</param>
/// <param name="IsPrivate">2.46.1.40. The radio scrambles what it transmits.</param>
/// <param name="PrivacyKey">2.46.1.52. The name of the key of Enhanced Privacy.</param>
/// <param name="SymmetricKey">2.46.1.53. The name of the symmetric key (AES Alias) that the radio encrypts with, or null.</param>
/// <param name="HasFixedKey">2.46.1.73. The radio decrypts only with the key that this channel transmits with.</param>
/// <param name="IgnoresClearVoice">2.46.1.74. The radio doesn't play a call without privacy.</param>
/// <param name="RasKey">2.46.1.71. The name of the RAS key (RAS Alias), or null.</param>
public sealed record DigitalSettings(
    int ColorCode,
    int TimeSlot,
    string? Contact,
    string? RxGroupList,
    InCallCriteria InCallCriteria,
    bool IsPrivate,
    string? PrivacyKey,
    string? SymmetricKey,
    bool HasFixedKey,
    bool IgnoresClearVoice,
    string? RasKey);

public enum InCallCriteria { Always, FollowAdmitCriteria }

/// <param name="BandwidthKhz">2.46.1.4</param>
/// <param name="Squelch">2.46.1.14</param>
/// <param name="RxTplHz">2.46.3.6</param>
/// <param name="TxTplHz">2.46.3.28. The tone that the radio sends with its voice, or null.</param>
/// <param name="RxDpl">2.46.3.4, three octal digits. Without a tone and a code, the radio hears every signal (CSQ, 2.46.3.2).</param>
/// <param name="TxDpl">2.46.3.26</param>
public sealed record AnalogSettings(
    decimal BandwidthKhz, Squelch Squelch, decimal? RxTplHz, decimal? TxTplHz, string? RxDpl, string? TxDpl);

public enum Squelch { Normal, Tight }

/// <param name="Contact">The talk group.</param>
public sealed record TetraSettings(TetraMode Mode, string Contact);

public enum TetraMode
{
    /// <summary>Trunked mode: calls go through the base station of a network.</summary>
    Tmo,

    /// <summary>Direct mode: radios talk to each other on one frequency.</summary>
    Dmo,
}

/// <summary>The network of a TETRA radio (F4 manual, p. 30, My Info).</summary>
/// <param name="Mcc">The code of the country.</param>
/// <param name="Mnc">The code of the network in that country.</param>
/// <param name="Puk">Unlocks the radio after wrong PINs. The PIN itself is the password of the general settings.</param>
/// <param name="EmergencyContact">Who gets an emergency call in TMO, or null for the selected talk group (user manual, pp. 6–7).</param>
public sealed record TetraNetwork(
    int Mcc, int Mnc, string Puk, string? EmergencyContact, IReadOnlyList<StatusMessage> StatusMessages);

/// <summary>A message that the dealer defines, so that the user sends it without typing (F4 manual, p. 23).</summary>
/// <param name="Number">What goes through the air. Every radio shows its own name for it.</param>
public sealed record StatusMessage(string Name, int Number);
