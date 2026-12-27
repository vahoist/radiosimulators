using System.Diagnostics;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Ui.Radios;

/// <summary>What the display shows when no menu is open.</summary>
/// <param name="Main">The line that stands out.</param>
public sealed record ScreenText(string Main, string Top = "", string Bottom = "");

public static class ScreenTextExtensions
{
    public static ScreenText ScreenText(this Radio radio)
    {
        var language = radio.Language;
        if (radio.Notice is { } notice)
        {
            return new(RadioTexts.Message(notice, language));
        }

        return radio.State switch
        {
            RadioState.Off => new(""),
            RadioState.StartingUp => new(radio.Model.Name),
            RadioState.EnteringPassword => new(
                new string('*', radio.EnteredDigits).PadRight(4, '_'), RadioTexts.Name(ScreenWord.Password, language)),
            RadioState.Locked => new(RadioTexts.Name(ScreenWord.RadioLocked, language)),
            RadioState.SendingEmergency => new(RadioTexts.Name(ScreenWord.Emergency, language), radio.Zone.Name, radio.Channel?.Name ?? ""),
            RadioState.Transmitting or RadioState.WakingRepeater => WhileTransmitting(radio.Transmission!),
            RadioState.Receiving => WhileReceiving(radio.IncomingCall!, radio),
            _ when radio.DialedNumber.Length > 0 => new(radio.DialedNumber + "_", RadioTexts.Name(ScreenWord.ChannelNumber, language)),
            // The guides don't give the words for an empty position, so these are ours.
            _ => new(radio.Channel?.Name ?? RadioTexts.Name(ScreenWord.Unprogrammed, language), radio.Zone.Name),
        };
    }

    /// <summary>Keypad guide, p. 29: the alias of the called group or radio.</summary>
    private static ScreenText WhileTransmitting(Transmission transmission) => transmission.Contact is { } contact
        ? new(contact.Name, transmission.Channel.Name)
        : new(transmission.Channel.Name);

    /// <summary>Keypad guide, pp. 24–26: the caller, and then the group or "All Call".</summary>
    private static ScreenText WhileReceiving(IncomingCall call, Radio radio)
    {
        if (call.CallType is null)
        {
            return new((call.Channel ?? radio.Channel)?.Name ?? "", radio.Zone.Name);
        }

        return new(
            AliasOf(CallType.Private, call.CallerId),
            Bottom: call.CallType switch
            {
                CallType.Group => AliasOf(CallType.Group, call.GroupId),
                CallType.All => RadioTexts.Name(CallType.All, radio.Language),
                CallType.Private => "",
                _ => throw new UnreachableException(),
            });

        string AliasOf(CallType type, int? id) => radio.Configuration.Contacts
            .FirstOrDefault(contact => contact.CallType == type && contact.CallId == id)?.Name ?? id?.ToString() ?? "";
    }
}
