using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Air;

/// <summary>Decides whether a radio hears a signal. The section numbers are from the CPS help, MN006055A01-AB.</summary>
public static class Receiver
{
    /// <param name="signal">The signal.</param>
    /// <param name="isInRange">Whether the signal arrives at the place of the radio.</param>
    /// <returns>The result, and the channel that hears the signal. While the radio scans, it can be any channel of the scan list.</returns>
    public static (Reception Reception, Channel? Channel) Judge(Signal signal, bool isInRange, Radio radio)
    {
        if (!radio.IsReady)
        {
            return (new(MissReason.RadioOff), null);
        }
        if (radio.ListeningChannels.Count == 0)
        {
            return (new(MissReason.UnprogrammedChannel), null);
        }

        var best = radio.ListeningChannels
            .Select(channel => (
                Reception: Judge(signal, isInRange, new Listener(radio.Configuration, channel, radio.IsMonitoring, radio.UsesRepeater(channel))),
                Channel: (Channel?)channel))
            // An equal result keeps the first channel, which is the selected one.
            .MaxBy(result => result.Reception.Miss is { } miss ? (int)miss : int.MaxValue);
        var isSending = radio.State is RadioState.Transmitting or RadioState.SendingEmergency or RadioState.WakingRepeater;
        return best.Reception.IsHeard && isSending ? (new(MissReason.Transmitting), null) : best;
    }

    /// <summary>Decides only by the settings, for a radio that is on and has nothing else to do.</summary>
    internal static Reception Judge(Signal signal, bool isInRange, Listener listener)
    {
        if (!isInRange)
        {
            return new(MissReason.OutOfRange);
        }
        var channel = listener.Channel;
        if ((signal.Tetra is null) != (channel.Tetra is null))
        {
            return new(
                MissReason.DifferentTechnology,
                signal.Tetra is null ? Technology.Dmr : Technology.Tetra,
                channel.Tetra is null ? Technology.Dmr : Technology.Tetra);
        }
        if (signal.Tetra?.Mode != channel.Tetra?.Mode)
        {
            return new(MissReason.DifferentTetraMode, signal.Tetra!.Mode, channel.Tetra!.Mode);
        }
        // In TMO, the network and the radio choose the frequency themselves.
        if (signal.Tetra is not { Mode: TetraMode.Tmo } && signal.FrequencyMhz != channel.RxFrequencyMhz)
        {
            return new(MissReason.DifferentFrequency, signal.FrequencyMhz, channel.RxFrequencyMhz);
        }
        if (signal.Tetra is { } tetra)
        {
            return JudgeTetra(tetra.Target, listener);
        }
        if ((signal.Digital is null) != (channel.Digital is null))
        {
            return new(
                MissReason.DifferentMode,
                signal.Digital is null ? ChannelType.Analog : ChannelType.Digital,
                channel.Digital is null ? ChannelType.Analog : ChannelType.Digital);
        }
        return signal.Digital is { } digital
            ? JudgeDigital(digital, listener, channel.Digital!)
            : JudgeAnalog(signal.Analog!, listener, channel.Analog!);
    }

    private static Reception JudgeDigital(DigitalSignal signal, Listener listener, DigitalSettings settings)
    {
        var configuration = listener.Configuration;
        // 2.46.1.8
        if (signal.ColorCode != settings.ColorCode)
        {
            return new(MissReason.DifferentColorCode, signal.ColorCode, settings.ColorCode);
        }
        // 2.46.1.47: the slot counts only for a repeater. A direct call doesn't have one.
        if (signal.TimeSlot is { } slot && listener.UsesRepeater && slot != settings.TimeSlot)
        {
            return new(MissReason.DifferentTimeSlot, slot, settings.TimeSlot);
        }
        if (JudgeTarget(signal.Target, configuration, GroupsOf(configuration, settings)) is { } miss)
        {
            return miss;
        }
        return signal.Privacy is { } privacy ? JudgePrivacy(privacy, configuration.Privacy) : new(null);
    }

    /// <summary>A TETRA radio hears its selected talk group and the calls to itself (PT580H Plus user manual, p. 6).</summary>
    private static Reception JudgeTetra(CallTarget target, Listener listener)
    {
        var configuration = listener.Configuration;
        var group = configuration.Contacts.First(contact => contact.Name == listener.Channel.Tetra!.Contact).CallId;
        return JudgeTarget(target, configuration, [group]) ?? new(null);
    }

    /// <returns>Null when the call is for this radio.</returns>
    private static Reception? JudgeTarget(CallTarget target, RadioConfiguration configuration, IEnumerable<int> groups) => target.CallType switch
    {
        CallType.Private when target.CalledId != configuration.General.RadioId =>
            new(MissReason.AnotherRadio, target.CalledId, configuration.General.RadioId),
        CallType.Group when !groups.Contains(target.CalledId) => new(MissReason.AnotherGroup, target.CalledId),
        _ => null,
    };

    /// <summary>The group of the channel's own contact is always heard, even without a group list (2.46.3.18).</summary>
    private static IEnumerable<int> GroupsOf(RadioConfiguration configuration, DigitalSettings settings)
    {
        var listed = configuration.RxGroupLists
            .FirstOrDefault(list => list.Name == settings.RxGroupList)?.Contacts ?? [];
        return configuration.Contacts
            .Where(contact => contact.CallType == CallType.Group
                && (contact.Name == settings.Contact || listed.Contains(contact.Name)))
            .Select(contact => contact.CallId);
    }

    /// <summary>
    /// The receiver needs the same key, but it needn't scramble its own voice (2.10.3.1). The help says only that the keys
    /// must be equal. What another key sounds like is a simplification.
    /// </summary>
    private static Reception JudgePrivacy(PrivacyCode sent, PrivacySettings own)
    {
        string? value;
        if (sent.KeyId is { } id)
        {
            value = own.Type == PrivacyType.Enhanced ? own.Keys.FirstOrDefault(key => key.Id == id)?.Value : null;
            if (value is null)
            {
                return new(MissReason.UnknownPrivacyKey, id);
            }
        }
        else
        {
            value = own.Type == PrivacyType.Basic ? own.BasicKey.ToString() : null;
        }
        return value == sent.Value ? new(null) : new(null) { IsScrambled = true };
    }

    private static Reception JudgeAnalog(AnalogSignal signal, Listener listener, AnalogSettings settings)
    {
        // A real radio may still play a distorted voice. The simulator treats a different bandwidth as not received.
        if (signal.BandwidthKhz != settings.BandwidthKhz)
        {
            return new(MissReason.DifferentBandwidth, signal.BandwidthKhz, settings.BandwidthKhz);
        }
        // 2.46.3.2: with CSQ the radio hears everything. The monitor opens the other two as well (2.6.2.1).
        var isOpen = listener.IsMonitoring || (settings.RxTplHz is null && settings.RxDpl is null);
        if (isOpen || (settings.RxTplHz == signal.TplHz && settings.RxDpl == signal.Dpl))
        {
            return new(null);
        }
        return new(MissReason.DifferentTone, (object?)signal.TplHz ?? signal.Dpl, (object?)settings.RxTplHz ?? settings.RxDpl);
    }
}

/// <summary>What decides about a signal on one channel of a radio.</summary>
internal sealed record Listener(RadioConfiguration Configuration, Channel Channel, bool IsMonitoring, bool UsesRepeater);
