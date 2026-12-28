using System.Diagnostics;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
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
            RadioState.EnteringPassword => Code(ScreenWord.Password, 4),
            RadioState.EnteringPuk => Code(ScreenWord.Puk, 8),
            RadioState.ChoosingPassword => Code(ScreenWord.NewPassword, 4),
            RadioState.Locked => new(radio.Word(ScreenWord.RadioLocked)),
            RadioState.SendingEmergency => new(radio.Word(ScreenWord.Emergency), radio.Zone.Name, radio.Channel?.Name ?? ""),
            RadioState.Transmitting or RadioState.WakingRepeater => WhileTransmitting(radio.Transmission!),
            RadioState.Receiving => WhileReceiving(radio.IncomingCall!, radio),
            // DM4000 guide 9.3. The guide doesn't give the words, so the layout is ours.
            _ when radio.OfferedPosition is { } position => new(
                radio.Zone.Channels.ElementAtOrDefault(position - 1)?.Name ?? radio.Word(ScreenWord.Unprogrammed),
                $"{radio.Word(ScreenWord.ChannelNumber)}: {position}/{radio.KnobPositions}"),
            _ when radio.DialedNumber.Length > 0 => new(radio.DialedNumber + "_", radio.Word(
                radio.Model.Has(Shortcut.IndividualDial) ? ScreenWord.RadioNumber : ScreenWord.ChannelNumber)),
            _ when radio.IsOutOfService => new(radio.Word(ScreenWord.NoService), radio.Zone.Name),
            // PT580H Plus user manual, p. 6: the home screen shows the number of the group.
            _ when radio.Channel is { Tetra: { } tetra } group => new(group.Name, radio.Zone.Name, NumberOf(tetra.Contact)),
            // The guides don't give the words for an empty position, so these are ours.
            _ => new(radio.Channel?.Name ?? radio.Word(ScreenWord.Unprogrammed), radio.Zone.Name),
        };

        ScreenText Code(ScreenWord word, int length) => new(new string('*', radio.EnteredDigits).PadRight(length, '_'), radio.Word(word));

        string NumberOf(string contact) => radio.Configuration.Contacts.First(item => item.Name == contact).CallId.ToString();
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
                CallType.All => radio.Word(CallType.All),
                CallType.Private => "",
                _ => throw new UnreachableException(),
            });

        string AliasOf(CallType type, int? id) => radio.Configuration.Contacts
            .FirstOrDefault(contact => contact.CallType == type && contact.CallId == id)?.Name ?? id?.ToString() ?? "";
    }
}
