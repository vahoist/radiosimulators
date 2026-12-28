namespace RadioSimulator.Engine.Air;

/// <summary>Whether a radio hears a signal, and why.</summary>
/// <param name="Miss">Why the radio doesn't hear it, or null when it does.</param>
/// <param name="Sent">The value of the signal that decided it, when there is one.</param>
/// <param name="Expected">The value that the radio is set to.</param>
public sealed record Reception(MissReason? Miss, object? Sent = null, object? Expected = null)
{
    public bool IsHeard => Miss is null;

    /// <summary>The radio plays the call, but its privacy key is different, so nobody understands the voice.</summary>
    public bool IsScrambled { get; init; }
}

/// <summary>The checks of a signal, in the order that a radio makes them. A later reason is closer to hearing the call.</summary>
public enum MissReason
{
    /// <summary>The radio is off, starting, or locked.</summary>
    RadioOff,

    UnprogrammedChannel,

    /// <summary>The caller has lost its repeater, so nobody sends the call on.</summary>
    NotRelayed,

    OutOfRange,

    /// <summary>One is TETRA, and the other is DMR or analogue. They can't hear each other at all.</summary>
    DifferentTechnology,

    /// <summary>One uses the network (TMO), and the other talks directly (DMO).</summary>
    DifferentTetraMode,

    /// <summary>In TMO, the radio isn't registered at a base station that sends the call.</summary>
    NotRegistered,

    DifferentFrequency,

    /// <summary>One is digital and the other analogue.</summary>
    DifferentMode,

    DifferentBandwidth,
    DifferentColorCode,
    DifferentTimeSlot,

    /// <summary>The call is for a group that the channel doesn't listen to.</summary>
    AnotherGroup,

    /// <summary>The private call is for another radio.</summary>
    AnotherRadio,

    /// <summary>The TPL tone or DPL code differs.</summary>
    DifferentTone,

    /// <summary>The radio doesn't have the enhanced or symmetric key with this ID.</summary>
    UnknownPrivacyKey,

    /// <summary>The call has no privacy, and the channel plays only calls with it.</summary>
    ClearVoiceIgnored,

    /// <summary>The radio transmits, so it can't receive.</summary>
    Transmitting,

    /// <summary>The radio already plays another call.</summary>
    InAnotherCall,
}
