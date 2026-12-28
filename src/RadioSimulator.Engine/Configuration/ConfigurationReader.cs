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

    // 2.10.3.3 and 2.10.4.2
    private const int MaxPrivacyKeys = 16;

    // 2.10.5.2
    private const int MaxRasKeys = 16;

    // User manual of the PT580H Plus, p. 5
    private const string DefaultPuk = "12345678";

    private static readonly string[] AnalogFields = ["bandwidthKhz", "squelch", "rxTplHz", "txTplHz", "rxDpl", "txDpl"];

    private static readonly string[] DigitalFields =
        ["colorCode", "timeSlot", "rxGroupList", "inCallCriteria", "privacy", "privacyKey", "symmetricKey", "fixedPrivacyKey", "ignoreClearVoice", "rasKey"];

    /// <summary>The fields that analogue and digital channels share, but talk groups don't have.</summary>
    private static readonly string[] ChannelFields =
        ["rxFrequencyMhz", "txFrequencyMhz", "allowTalkaround", "power", "rekeyDelaySeconds", "admitCriteria", "scanList"];

    private static readonly decimal[] MenuHangTimes = [5, 10, 15, 20, 25, 30, 60, 120];

    public static ConfigurationResult Read(string json)
    {
        var (configuration, problems) = JsonFile.Read(
            json, RadioConfiguration.FormatVersion, ReadConfiguration, ReferenceChecker.Check);
        return new(configuration, problems);
    }

    /// <summary>The limits cover every radio model. The model of the radio narrows them to its own band.</summary>
    internal static decimal ReadFrequency(FieldReader channel, string field) => channel.Number(field, 136, 527, step: null);

    private static RadioConfiguration ReadConfiguration(FieldReader file) => new(
        file.Object("general", ReadGeneral),
        file.Object("buttons", ReadButtons),
        file.Object("menu", ReadMenu),
        file.Object("privacy", ReadPrivacy),
        file.Object("ras", ReadRasKeys),
        file.Objects("contacts", ReadContact),
        file.Objects("rxGroupLists", list => new RxGroupList(list.Text("name", MaxNameLength), list.Texts("contacts"))),
        file.Objects("scanLists", ReadScanList),
        ReadZones(file),
        file.Has("tetra") ? file.Object("tetra", ReadTetra) : null);

    private static GeneralSettings ReadGeneral(FieldReader general) => new(
        general.WholeNumber("radioId", 1, 16776415),
        general.Text("radioAlias", MaxNameLength),
        general.Choice<RadioLanguage>("language", RadioLanguage.En),
        ReadPassword(general),
        general.YesOrNo("allTones", true),
        general.Choice<TalkPermitTone>("talkPermitTone", TalkPermitTone.AnalogAndDigital),
        general.YesOrNo("voiceAnnouncement", true),
        Milliseconds(general.Number("groupCallHangTimeMs", 0, 7000, 500, fallback: 3000)),
        Milliseconds(general.Number("privateCallHangTimeMs", 0, 7000, 500, fallback: 3000)));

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

    /// <summary>The codes have 10 and 14 bits in the TETRA standard, and a country code has three digits.</summary>
    private static TetraNetwork ReadTetra(FieldReader tetra) => new(
        ReadMcc(tetra), ReadMnc(tetra), ReadPuk(tetra), tetra.OptionalText("emergencyContact", MaxNameLength),
        tetra.Objects("statusMessages", status => new StatusMessage(
            status.Text("name", MaxNameLength), status.WholeNumber("number", 1, 65535))));

    internal static int ReadMcc(FieldReader network) => network.WholeNumber("mcc", 1, 999);

    internal static int ReadMnc(FieldReader network) => network.WholeNumber("mnc", 0, 16383);

    private static string ReadPuk(FieldReader tetra)
    {
        var puk = tetra.OptionalText("puk", int.MaxValue) ?? DefaultPuk;
        if (puk.Length > 0 && (puk.Length != DefaultPuk.Length || !puk.All(char.IsAsciiDigit)))
        {
            tetra.Report("puk", ProblemKind.EightDigitsExpected);
        }
        return puk;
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
        menu.Choices("items", Enum.GetValues<MenuFeature>()));

    private static PrivacySettings ReadPrivacy(FieldReader privacy)
    {
        var type = privacy.Choice<PrivacyType>("type", PrivacyType.None);
        int? basicKey = null;
        if (type == PrivacyType.Basic)
        {
            basicKey = privacy.WholeNumber("basicKey", 1, 255);
        }
        else
        {
            ReportPresent(privacy, ProblemKind.BasicPrivacyOnly, "basicKey");
        }

        var keys = ReadKeys(privacy, "keys", maxDigits: 10, ProblemKind.HexKeyExpected);
        if (type != PrivacyType.Enhanced)
        {
            ReportPresent(privacy, ProblemKind.EnhancedPrivacyOnly, "keys");
        }
        else if (keys.Count == 0)
        {
            privacy.Report("keys", ProblemKind.Missing);
        }

        var symmetricKeys = ReadKeys(privacy, "symmetricKeys", maxDigits: 64, ProblemKind.LongHexKeyExpected);
        if (type == PrivacyType.Basic)
        {
            ReportPresent(privacy, ProblemKind.OnePrivacyOnly, "symmetricKeys");
        }
        return new(type, basicKey, keys, symmetricKeys);
    }

    private static IReadOnlyList<PrivacyKey> ReadKeys(FieldReader privacy, string field, int maxDigits, ProblemKind wrongValue)
    {
        var keys = privacy.Objects(field, key => new PrivacyKey(
            key.WholeNumber("id", 1, 255), key.Text("name", MaxNameLength), ReadKeyValue(key, maxDigits, wrongValue)));
        if (keys.Count > MaxPrivacyKeys)
        {
            privacy.Report(field, ProblemKind.TooMany, MaxPrivacyKeys);
        }
        return keys;
    }

    /// <summary>The value has only hexadecimal digits. It can't be zero or the largest number (2.10.3.7 and 2.10.4.6).</summary>
    private static string ReadKeyValue(FieldReader key, int maxDigits, ProblemKind wrongValue)
    {
        var value = key.Text("value", int.MaxValue);
        if (value.Length > 0 && (value.Length > maxDigits || !value.All(char.IsAsciiHexDigit)
            || value.Trim('0').Length == 0 || value.Equals(new string('F', maxDigits), StringComparison.OrdinalIgnoreCase)))
        {
            key.Report("value", wrongValue);
        }
        return value.TrimStart('0').ToUpperInvariant();
    }

    private static IReadOnlyList<RasKey> ReadRasKeys(FieldReader ras)
    {
        var keys = ras.Objects("keys", key => new RasKey(key.Text("name", MaxNameLength), ReadRasKey(key, "value")));
        if (keys.Count > MaxRasKeys)
        {
            ras.Report("keys", ProblemKind.TooMany, MaxRasKeys);
        }
        return keys;
    }

    internal static string ReadRasKey(FieldReader item, string field)
    {
        var value = item.Text(field, int.MaxValue);
        if (value.Length > 0 && !RasKey.IsValid(value))
        {
            item.Report(field, ProblemKind.RasKeyExpected);
        }
        return value;
    }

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
        if (type == ChannelType.Tetra)
        {
            return ReadTalkGroup(channel, name);
        }
        ReportPresent(channel, ProblemKind.TetraOnly, "mode", "frequencyMhz");
        var rx = ReadFrequency(channel, "rxFrequencyMhz");
        var tx = ReadFrequency(channel, "txFrequencyMhz");
        var rxOnly = channel.YesOrNo("rxOnly", false);
        var isDigital = type == ChannelType.Digital;
        if (isDigital)
        {
            ReportPresent(channel, ProblemKind.AnalogOnly, AnalogFields);
        }
        else
        {
            ReportPresent(channel, ProblemKind.DigitalOnly, [.. DigitalFields, "contact"]);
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
            isDigital ? null : ReadAnalog(channel),
            Tetra: null);
    }

    private static Channel ReadTalkGroup(FieldReader group, string name)
    {
        ReportPresent(group, ProblemKind.NotOnTetra, [.. AnalogFields, .. DigitalFields, .. ChannelFields]);
        var mode = group.Choice<TetraMode>("mode");
        var frequency = 0m;
        if (mode == TetraMode.Dmo)
        {
            frequency = ReadFrequency(group, "frequencyMhz");
        }
        else
        {
            ReportPresent(group, ProblemKind.DmoOnly, "frequencyMhz");
        }
        return new(
            name,
            frequency,
            frequency,
            group.YesOrNo("rxOnly", false),
            AllowTalkaround: false,
            // The network and the radio agree on the power themselves, so it isn't a setting.
            PowerLevel.High,
            ReadTimeOutTimer(group, isDigital: true),
            RekeyDelay: TimeSpan.Zero,
            // While somebody talks, nobody else in the group can.
            AdmitCriteria.ChannelFree,
            ScanList: null,
            Digital: null,
            Analog: null,
            new(mode, group.Text("contact", MaxNameLength)));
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
        else if (criteria == AdmitCriteria.CorrectPl && !channel.Has("rxTplHz") && !channel.Has("rxDpl"))
        {
            channel.Report("rxTplHz", ProblemKind.Missing);
        }
        return criteria;
    }

    private static DigitalSettings ReadDigital(FieldReader channel) => new(
        channel.WholeNumber("colorCode", 0, 15),
        channel.WholeNumber("timeSlot", 1, 2, fallback: 1),
        channel.OptionalText("contact", MaxNameLength),
        channel.OptionalText("rxGroupList", MaxNameLength),
        channel.Choice<InCallCriteria>("inCallCriteria", InCallCriteria.FollowAdmitCriteria),
        channel.YesOrNo("privacy", false),
        channel.OptionalText("privacyKey", MaxNameLength),
        channel.OptionalText("symmetricKey", MaxNameLength),
        channel.YesOrNo("fixedPrivacyKey", false),
        channel.YesOrNo("ignoreClearVoice", false),
        channel.OptionalText("rasKey", MaxNameLength));

    private static AnalogSettings ReadAnalog(FieldReader channel) => new(
        channel.NumberChoice("bandwidthKhz", [12.5m, 20, 25], fallback: 12.5m),
        channel.Choice<Squelch>("squelch", Squelch.Normal),
        ReadTpl(channel, "rxTplHz"),
        ReadTpl(channel, "txTplHz"),
        ReadDpl(channel, "rxDpl", "rxTplHz"),
        ReadDpl(channel, "txDpl", "txTplHz"));

    private static decimal? ReadTpl(FieldReader channel, string field) =>
        channel.Has(field) ? channel.Number(field, 67, 255, step: 0.1m) : null;

    private static string? ReadDpl(FieldReader channel, string field, string toneField)
    {
        if (channel.OptionalText(field, int.MaxValue) is not { } code)
        {
            return null;
        }
        if (code.Length > 0 && (code.Length != 3 || code.Any(digit => digit is < '0' or > '7')))
        {
            channel.Report(field, ProblemKind.OctalCodeExpected);
        }
        // The squelch type is either a tone or a code (2.46.3.2).
        if (channel.Has(toneField))
        {
            channel.Report(field, ProblemKind.ToneOrCode);
        }
        return code;
    }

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
