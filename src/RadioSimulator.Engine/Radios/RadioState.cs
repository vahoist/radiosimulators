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

    Idle,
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
}

/// <summary>What the radio is sending. It stays the same until PTT is released, even if a knob turns.</summary>
/// <param name="Contact">Who is called, or null on an analogue channel.</param>
public sealed record Transmission(Channel Channel, decimal FrequencyMhz, PowerLevel Power, Contact? Contact);

/// <summary>A call that the radio plays to its user.</summary>
/// <param name="CallType">Null on an analogue channel.</param>
/// <param name="CallerId">Null on an analogue channel.</param>
public sealed record IncomingCall(CallType? CallType, int? CallerId, bool IsEncrypted = false, bool IsEmergency = false);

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

public enum RadioTone
{
    /// <summary>A high tone: a function is on, or an action worked.</summary>
    Positive,

    /// <summary>A low tone: a function is off, or an action didn't work.</summary>
    Negative,
}

/// <summary>What the radio says aloud.</summary>
/// <param name="Channel">Null when nothing is programmed at this position.</param>
public sealed record Announcement(Zone Zone, int ChannelPosition, Channel? Channel);
