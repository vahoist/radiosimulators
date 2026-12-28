using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Air;

/// <summary>What a radio or a repeater sends into the air.</summary>
/// <param name="Watts">The power of the transmitter, which decides the range.</param>
/// <param name="Digital">Null on an analogue channel.</param>
/// <param name="Analog">Null on a digital channel.</param>
/// <param name="Tetra">Null when the signal isn't TETRA.</param>
public sealed record Signal(
    decimal FrequencyMhz, PowerLevel Power, decimal Watts, DigitalSignal? Digital, AnalogSignal? Analog, TetraSignal? Tetra, bool IsEmergency = false)
{
    /// <summary>Who calls whom, or null in an analogue call, which goes to everybody.</summary>
    public CallTarget? Target => Digital?.Target ?? Tetra?.Target;

    /// <summary>What the radio sends now, or null.</summary>
    public static Signal? Of(Radio radio) => radio.State switch
    {
        RadioState.Transmitting when radio.Transmission is { } sent => From(radio, sent.Channel, sent.FrequencyMhz, sent.Power, sent.Contact),
        // The simulator sends alarms only on digital channels. Analogue ones need MDC signalling, which it doesn't have.
        RadioState.SendingEmergency when radio.Channel is { Analog: null } channel => From(
            radio, channel, radio.TransmitFrequencyOf(channel), radio.PowerOf(channel), radio.EmergencyContactOf(channel)) with { IsEmergency = true },
        _ => null,
    };

    /// <summary>What the radio would send if it called a contact on a channel.</summary>
    internal static Signal For(Radio radio, Channel channel, Contact? contact) =>
        From(radio, channel, radio.TransmitFrequencyOf(channel), radio.PowerOf(channel), contact);

    private static Signal From(Radio radio, Channel channel, decimal frequency, PowerLevel power, Contact? contact) => new(
        frequency,
        power,
        Range.WattsOf(radio.Model.Bands, frequency, power),
        channel.Digital is { } digital
            ? new(
                digital.ColorCode,
                radio.UsesRepeater(channel) ? digital.TimeSlot : null,
                TargetOf(radio, contact),
                PrivacyCode.Of(radio.Configuration.Privacy, digital),
                radio.UsesRepeater(channel) ? radio.Configuration.RasKeyOf(digital) : null)
            : null,
        channel.Analog is { } analog ? new(analog.BandwidthKhz, analog.TxTplHz, analog.TxDpl) : null,
        channel.Tetra is { } tetra ? new(tetra.Mode, TargetOf(radio, contact)) : null);

    private static CallTarget TargetOf(Radio radio, Contact? contact) =>
        new(contact?.CallType ?? CallType.Group, contact?.CallId ?? 0, radio.Configuration.General.RadioId);
}

/// <param name="TimeSlot">Null when the signal goes directly to other radios. They don't check a slot (CPS 2.46.1.47).</param>
/// <param name="Privacy">Null when the voice isn't scrambled.</param>
/// <param name="RasKey">What the radio shows to a repeater with Restricted Access to System, or null (CPS 2.10.5).</param>
public sealed record DigitalSignal(int ColorCode, int? TimeSlot, CallTarget Target, PrivacyCode? Privacy, string? RasKey);

public sealed record TetraSignal(TetraMode Mode, CallTarget Target);

/// <param name="CalledId">The ID of the called group or radio.</param>
public sealed record CallTarget(CallType CallType, int CalledId, int CallerId);

/// <param name="TplHz">The tone that goes with the voice, or null.</param>
/// <param name="Dpl">The code that goes with the voice, or null.</param>
public sealed record AnalogSignal(decimal BandwidthKhz, decimal? TplHz, string? Dpl);

/// <summary>The key that a voice is scrambled with.</summary>
/// <param name="KeyId">Null with Basic Privacy, which has only one key.</param>
public sealed record PrivacyCode(PrivacyKind Kind, int? KeyId, string Value)
{
    internal static PrivacyCode? Of(PrivacySettings privacy, DigitalSettings digital)
    {
        if (digital.SymmetricKey is { } name)
        {
            var symmetric = privacy.SymmetricKeys.First(key => key.Name == name);
            return new(PrivacyKind.Symmetric, symmetric.Id, symmetric.Value);
        }
        if (!digital.IsPrivate)
        {
            return null;
        }
        if (privacy.Type == PrivacyType.Basic)
        {
            return new(PrivacyKind.Basic, null, privacy.BasicKey.ToString()!);
        }
        var key = privacy.Keys.First(key => key.Name == digital.PrivacyKey);
        return new(PrivacyKind.Enhanced, key.Id, key.Value);
    }
}

public enum PrivacyKind { Basic, Enhanced, Symmetric }

/// <summary>The kind and ID of a key, which go through the air without protection.</summary>
public sealed record PrivacyKeyId(PrivacyKind Kind, int Id);
