using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Radios;

public enum RadioState
{
    Off,
    StartingUp,

    /// <summary>The radio waits for its power-on password.</summary>
    EnteringPassword,

    /// <summary>Three wrong passwords stop the radio for 15 minutes.</summary>
    Locked,

    /// <summary>After three wrong passwords, the radio waits for its PUK.</summary>
    EnteringPuk,

    /// <summary>After the PUK, the user chooses a new password.</summary>
    ChoosingPassword,

    Idle,

    /// <summary>PTT is pressed, and the radio wakes a sleeping repeater before the user can talk.</summary>
    WakingRepeater,

    Transmitting,
    Receiving,
    Menu,

    /// <summary>The radio sends an emergency alarm and waits for an answer.</summary>
    SendingEmergency,
}

/// <summary>Why pressing PTT didn't start a transmission.</summary>
public enum TransmitBlock
{
    UnprogrammedChannel,
    ReceiveOnlyChannel,
    NoContact,
    RekeyDelay,

    /// <summary>The channel's Admit Criteria don't allow transmitting now.</summary>
    ChannelBusy,

    /// <summary>The channel needs a repeater, and no repeater answers.</summary>
    NoRepeater,

    /// <summary>The slot of the repeater carries another call, or is kept for the answer to it.</summary>
    SlotBusy,

    /// <summary>In TMO, the radio has no base station.</summary>
    NoNetwork,

    /// <summary>All slots of the base station carry other calls.</summary>
    NetworkBusy,
}

/// <summary>What the repeater of a channel says when a radio wants to transmit.</summary>
public enum RepeaterAnswer
{
    Ready,
    Asleep,

    /// <summary>The slot is reserved for another call.</summary>
    SlotBusy,

    None,
}

/// <summary>What the radio is sending. It stays the same until PTT is released, even if a knob turns.</summary>
/// <param name="Contact">Who is called, or null on an analogue channel.</param>
public sealed record Transmission(Channel Channel, decimal FrequencyMhz, PowerLevel Power, Contact? Contact);

/// <summary>A call that the radio plays to its user.</summary>
/// <param name="CallType">Null on an analogue channel.</param>
/// <param name="CallerId">Null on an analogue channel.</param>
/// <param name="GroupId">The called group, or null when the call isn't for a group.</param>
/// <param name="Channel">The channel of the call while the radio scans, or null for the selected channel.</param>
public sealed record IncomingCall(
    CallType? CallType, int? CallerId, bool IsEncrypted = false, bool IsEmergency = false, int? GroupId = null, Channel? Channel = null);

/// <summary>A signal on the channel that the radio doesn't play.</summary>
public enum ChannelActivity
{
    None,

    /// <summary>A digital call with this channel's colour code, for somebody else.</summary>
    SameColorCode,

    /// <summary>Any other signal.</summary>
    Other,
}

public enum BatteryLevel { Low, Fair, High }

/// <summary>The signals of the radio's speaker. The simulator plays tones only, never voice.</summary>
public enum RadioTone
{
    /// <summary>The start and its self-test succeeded (Guide 2.8, CPS 2.4.11.5).</summary>
    PowerUp,

    /// <summary>A high tone: a function is on, or an action worked.</summary>
    Positive,

    /// <summary>A low tone: a function is off, or an action didn't work.</summary>
    Negative,

    /// <summary>A tone without a high or low meaning.</summary>
    Alert,

    /// <summary>The user can talk now (CPS 2.4.11.8).</summary>
    TalkPermit,

    /// <summary>A key of the keypad was pressed.</summary>
    Key,

    /// <summary>Continuous: the user must release PTT.</summary>
    TalkProhibit,

    /// <summary>Continuous: the radio waits for its password.</summary>
    PasswordPrompt,

    /// <summary>Somebody received the user's emergency alarm.</summary>
    EmergencyAcknowledged,

    /// <summary>An emergency call. It sounds even when the tones are off (CPS 2.4.11.1).</summary>
    EmergencyReceived,
}

/// <summary>What the radio says aloud.</summary>
/// <param name="Channel">Null when nothing is programmed at this position.</param>
public sealed record Announcement(Zone Zone, int ChannelPosition, Channel? Channel);
