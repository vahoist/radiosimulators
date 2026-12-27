using System.Text.Json;

namespace RadioSimulator.Engine.Configuration;

/// <param name="Configuration">The configuration, or null when the file has problems.</param>
public sealed record ConfigurationResult(
    RadioConfiguration? Configuration, IReadOnlyList<ConfigurationProblem> Problems);

/// <summary>Reads a configuration file and finds everything that is wrong with it.</summary>
public static class ConfigurationReader
{
    // The help gives this length for radio aliases and group list names. The other names use it too.
    private const int MaxNameLength = 16;

    private static readonly decimal[] MenuHangTimes = [5, 10, 15, 20, 25, 30, 60, 120];

    public static ConfigurationResult Read(string json)
    {
        var problems = new List<ConfigurationProblem>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowDuplicateProperties = false,
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
        }
        catch (JsonException exception)
        {
            return new(null, [new("", ProblemKind.NotJson, (exception.LineNumber ?? 0) + 1)]);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new(null, [new("", ProblemKind.ObjectExpected)]);
            }

            var file = new FieldReader(document.RootElement, "", problems);
            // The other fields can have a different meaning in another version, so they aren't checked.
            if (!HasSupportedVersion(document.RootElement, file))
            {
                return new(null, problems);
            }

            var configuration = ReadConfiguration(file);
            file.ReportUnknownFields();
            // After a wrong field, names can look missing only because their list couldn't be read.
            if (problems.Count == 0)
            {
                ReferenceChecker.Check(configuration, problems);
            }
            return new(problems.Count == 0 ? configuration : null, problems);
        }
    }

    private static bool HasSupportedVersion(JsonElement root, FieldReader file)
    {
        if (!file.Has("formatVersion"))
        {
            file.Report("formatVersion", ProblemKind.Missing);
            return false;
        }
        if (root.GetProperty("formatVersion") is not { ValueKind: JsonValueKind.Number } version
            || !version.TryGetInt32(out var number)
            || number != RadioConfiguration.FormatVersion)
        {
            file.Report("formatVersion", ProblemKind.UnsupportedVersion, RadioConfiguration.FormatVersion);
            return false;
        }
        return true;
    }

    private static RadioConfiguration ReadConfiguration(FieldReader file) => new(
        file.Object("general", ReadGeneral),
        file.Object("buttons", ReadButtons),
        file.Object("menu", ReadMenu),
        file.Objects("contacts", ReadContact),
        file.Objects("rxGroupLists", list => new RxGroupList(list.Text("name", MaxNameLength), list.Texts("contacts"))),
        file.Objects("scanLists", ReadScanList),
        ReadZones(file));

    private static GeneralSettings ReadGeneral(FieldReader general) => new(
        general.WholeNumber("radioId", 1, 16776415),
        general.Text("radioAlias", MaxNameLength),
        general.Choice<RadioLanguage>("language", RadioLanguage.En),
        ReadPassword(general),
        general.YesOrNo("allTones", true),
        general.Choice<TalkPermitTone>("talkPermitTone", TalkPermitTone.AnalogAndDigital),
        general.YesOrNo("voiceAnnouncement", true));

    private static string? ReadPassword(FieldReader general)
    {
        if (general.OptionalText("password", int.MaxValue) is not { } password)
        {
            return null;
        }
        if (password.Length > 0 && (password.Length != 4 || !password.All(char.IsAsciiDigit)))
        {
            general.Report("password", ProblemKind.FourDigitsExpected);
        }
        return password;
    }

    private static ButtonSettings ReadButtons(FieldReader buttons)
    {
        var functions = new Dictionary<ProgrammableButton, ButtonFunctions>();
        foreach (var button in Enum.GetValues<ProgrammableButton>())
        {
            var field = JsonNamingPolicy.CamelCase.ConvertName(button.ToString());
            functions[button] = buttons.Object(field, press => new ButtonFunctions(
                press.Choice<ButtonFunction>("shortPress", ButtonFunction.Unassigned),
                press.Choice<ButtonFunction>("longPress", ButtonFunction.Unassigned)));
        }

        return new(
            Milliseconds(buttons.Number("longPressMs", 1000, 3750, 250, fallback: 1500)),
            Milliseconds(buttons.Number("emergencyShortPressMs", 50, 750, 50, fallback: 50)),
            functions);
    }

    private static MenuSettings ReadMenu(FieldReader menu) => new(
        menu.IsInfinite("hangTimeSeconds")
            ? null
            : Seconds(menu.NumberChoice("hangTimeSeconds", MenuHangTimes, fallback: 10)),
        menu.Choices("items", Enum.GetValues<MenuItem>()));

    private static Contact ReadContact(FieldReader contact)
    {
        var name = contact.Text("name", MaxNameLength);
        var callType = contact.Choice<CallType>("callType");
        var callId = callType == CallType.All
            ? contact.WholeNumber("callId", Contact.AllCallId, Contact.AllCallId, fallback: Contact.AllCallId)
            : contact.WholeNumber("callId", 1, 16776415);
        return new(name, callType, callId);
    }

    private static ScanList ReadScanList(FieldReader list) => new(
        list.Text("name", MaxNameLength),
        // An analogue channel also allows 0 ms (2.49.1.2). One list can hold both types, so the narrower range is used.
        Milliseconds(list.Number("hangTimeMs", 500, 10000, 500, fallback: 2000)),
        list.Objects("channels", member => new ScanMember(
            member.Text("zone", MaxNameLength), member.Text("channel", MaxNameLength))));

    private static IReadOnlyList<Zone> ReadZones(FieldReader file)
    {
        var zones = file.Objects("zones", zone => new Zone(
            zone.Text("name", MaxNameLength), zone.Objects("channels", ReadChannel)));
        if (zones.Count == 0 || zones.All(zone => zone.Channels.Count == 0))
        {
            file.Report("zones", ProblemKind.Missing);
        }
        return zones;
    }

    private static Channel ReadChannel(FieldReader channel)
    {
        var name = channel.Text("name", MaxNameLength);
        var type = channel.Choice<ChannelType>("type");
        // The limits cover every Motorola model in the plan. The radio model narrows them to its own band.
        var rx = channel.Number("rxFrequencyMhz", 136, 527, step: null);
        var tx = channel.Number("txFrequencyMhz", 136, 527, step: null);
        var rxOnly = channel.YesOrNo("rxOnly", false);
        var isDigital = type == ChannelType.Digital;
        if (isDigital)
        {
            ReportPresent(channel, ProblemKind.AnalogOnly, "bandwidthKhz", "squelch", "rxTplHz", "txTplHz");
        }
        else
        {
            ReportPresent(channel, ProblemKind.DigitalOnly, "colorCode", "timeSlot", "contact", "rxGroupList");
        }

        return new(
            name,
            rx,
            tx,
            rxOnly,
            ReadTalkaround(channel, isDigital, rxOnly, rx, tx),
            channel.Choice<PowerLevel>("power", PowerLevel.High),
            ReadTimeOutTimer(channel, isDigital),
            Seconds(channel.WholeNumber("rekeyDelaySeconds", 0, 255, fallback: 0)),
            ReadAdmitCriteria(channel, isDigital),
            channel.OptionalText("scanList", MaxNameLength),
            isDigital ? ReadDigital(channel) : null,
            isDigital ? null : ReadAnalog(channel));
    }

    private static bool ReadTalkaround(FieldReader channel, bool isDigital, bool rxOnly, decimal rx, decimal tx)
    {
        var allowed = channel.YesOrNo("allowTalkaround", false);
        if (!allowed)
        {
            return false;
        }
        if (rxOnly)
        {
            channel.Report("allowTalkaround", ProblemKind.NotOnReceiveOnly);
        }
        else if (isDigital && rx == tx)
        {
            channel.Report("allowTalkaround", ProblemKind.TalkaroundNeedsTwoFrequencies);
        }
        return true;
    }

    private static TimeSpan? ReadTimeOutTimer(FieldReader channel, bool isDigital)
    {
        if (!channel.IsInfinite("timeOutTimerSeconds"))
        {
            return Seconds(channel.Number("timeOutTimerSeconds", 15, 495, 15, fallback: 60));
        }
        if (isDigital)
        {
            channel.Report("timeOutTimerSeconds", ProblemKind.AnalogOnly);
        }
        return null;
    }

    private static AdmitCriteria ReadAdmitCriteria(FieldReader channel, bool isDigital)
    {
        var criteria = channel.Choice<AdmitCriteria>("admitCriteria", AdmitCriteria.Always);
        if (criteria == AdmitCriteria.ColorCodeFree && !isDigital)
        {
            channel.Report("admitCriteria", ProblemKind.DigitalOnly);
        }
        if (criteria == AdmitCriteria.CorrectPl && isDigital)
        {
            channel.Report("admitCriteria", ProblemKind.AnalogOnly);
        }
        else if (criteria == AdmitCriteria.CorrectPl && !channel.Has("rxTplHz"))
        {
            channel.Report("rxTplHz", ProblemKind.Missing);
        }
        return criteria;
    }

    private static DigitalSettings ReadDigital(FieldReader channel) => new(
        channel.WholeNumber("colorCode", 0, 15),
        channel.WholeNumber("timeSlot", 1, 2, fallback: 1),
        channel.OptionalText("contact", MaxNameLength),
        channel.OptionalText("rxGroupList", MaxNameLength));

    private static AnalogSettings ReadAnalog(FieldReader channel) => new(
        channel.NumberChoice("bandwidthKhz", [12.5m, 20, 25], fallback: 12.5m),
        channel.Choice<Squelch>("squelch", Squelch.Normal),
        ReadTpl(channel, "rxTplHz"),
        ReadTpl(channel, "txTplHz"));

    private static decimal? ReadTpl(FieldReader channel, string field) =>
        channel.Has(field) ? channel.Number(field, 67, 255, step: 0.1m) : null;

    private static void ReportPresent(FieldReader channel, ProblemKind kind, params string[] fields)
    {
        foreach (var field in fields.Where(channel.Has))
        {
            channel.Report(field, kind);
        }
    }

    private static TimeSpan Seconds(decimal value) => TimeSpan.FromSeconds((double)value);

    private static TimeSpan Milliseconds(decimal value) => TimeSpan.FromMilliseconds((double)value);
}
