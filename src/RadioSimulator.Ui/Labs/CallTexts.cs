using System.Diagnostics;
using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Repeaters;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Labs;

/// <summary>Says who calls whom, and why a radio hears the call or doesn't.</summary>
public static class CallTexts
{
    public static string Describe(this IStringLocalizer<InterfaceTexts> texts, LabCall call)
    {
        if (call.Signal.IsEmergency)
        {
            return texts["EmergencyAlarm"];
        }
        return call.Signal.Target switch
        {
            null => texts["AnalogueCall"],
            { CallType: CallType.Group } target => texts["GroupCallTo", NameOf(target)],
            { CallType: CallType.Private } target => texts["PrivateCallTo", NameOf(target)],
            { CallType: CallType.All } => texts["AllCallTo"],
            _ => throw new UnreachableException(),
        };

        // The name that the caller has programmed for the ID.
        string NameOf(CallTarget target) => call.Caller.Radio.Configuration.Contacts.FirstOrDefault(contact =>
            contact.CallType == target.CallType && contact.CallId == target.CalledId)?.Name ?? $"ID {target.CalledId}";
    }

    /// <summary>Why a radio gets no repeater, and what the user can do.</summary>
    /// <param name="check">Null when the lab has no repeater.</param>
    public static string Explain(this IStringLocalizer<InterfaceTexts> texts, RepeaterCheck? check) => check switch
    {
        null => texts["WhyNoRepeaterInLab"],
        { Miss: RepeaterMiss.Off } => texts["WhyRepeaterOff", check.Repeater.Name],
        { Miss: RepeaterMiss.DifferentUplink } => texts["WhyRepeaterUplink", check.Repeater.Name, check.RadioValue!, check.RepeaterValue!],
        { Miss: RepeaterMiss.DifferentDownlink } => texts["WhyRepeaterDownlink", check.Repeater.Name, check.RepeaterValue!, check.RadioValue!],
        { Miss: RepeaterMiss.OutOfRange } => texts["WhyRepeaterOutOfRange", check.Repeater.Name],
        { Miss: RepeaterMiss.DifferentColorCode } => texts["WhyRepeaterColorCode", check.Repeater.Name, check.RepeaterValue!, check.RadioValue!],
        { Miss: RepeaterMiss.AccessRefused, Access: AccessProblem.KeyNotExpected } => texts["WhyRasKeyNotExpected", check.Repeater.Name],
        { Miss: RepeaterMiss.AccessRefused, Access: AccessProblem.WrongKey } => texts["WhyWrongRasKey", check.Repeater.Name],
        { Miss: RepeaterMiss.AccessRefused, Access: AccessProblem.RadioIdNotAllowed } => texts["WhyRadioIdNotAllowed", check.Repeater.Name, check.RadioValue!],
        { Miss: RepeaterMiss.AccessRefused } => texts["WhyRasKeyMissing", check.Repeater.Name],
        // The cause has gone since the user pressed PTT.
        { Miss: null } => texts["RepeaterReadyNow", check.Repeater.Name],
        _ => throw new UnreachableException(),
    };

    public static string Details(this IStringLocalizer<InterfaceTexts> texts, Signal signal) =>
        signal.Tetra?.Mode == TetraMode.Tmo ? texts["TmoCallDetails"]
        : signal.Tetra is not null ? texts["DmoCallDetails", signal.FrequencyMhz]
        : texts["CallDetails", signal.FrequencyMhz, signal.Power == PowerLevel.High ? texts["HighPower"].Value : texts["LowPower"].Value];

    /// <summary>The kind of key that protects a call, or that there is none. Null for a call that can't have one here.</summary>
    public static string? Security(this IStringLocalizer<InterfaceTexts> texts, Signal signal) => signal.Digital switch
    {
        null => null,
        { Privacy: null } => texts["ClearCall"],
        { Privacy: { Kind: PrivacyKind.Basic } } => "Basic Privacy",
        { Privacy: { } privacy } => $"{NameOf(privacy.Kind)}, Key ID {privacy.KeyId}",
    };

    private static string NameOf(PrivacyKind kind) => kind switch
    {
        PrivacyKind.Basic => "Basic Privacy",
        PrivacyKind.Enhanced => "Enhanced Privacy",
        _ => "Symmetric Privacy (AES)",
    };

    /// <summary>Why a radio in TMO gets no network, and what the user can do.</summary>
    /// <param name="check">Null when the lab has no base station.</param>
    public static string Explain(this IStringLocalizer<InterfaceTexts> texts, BaseStationCheck? check) => check switch
    {
        null => texts["WhyNoBaseStationInLab"],
        { Miss: BaseStationMiss.Off } => texts["WhyBaseStationOff", check.Station.Name],
        { Miss: BaseStationMiss.AnotherNetwork } => texts["WhyAnotherNetwork", check.Station.Name, check.StationNetwork, check.RadioNetwork],
        { Miss: BaseStationMiss.OutOfRange } => texts["WhyBaseStationOutOfRange", check.Station.Name],
        // The radio registers now, or the cause has gone since the user pressed PTT.
        { Miss: null } => texts["BaseStationReadyNow", check.Station.Name],
        _ => throw new UnreachableException(),
    };

    private static string NameOf(object? mode) => mode is TetraMode.Tmo ? "TMO" : "DMO";

    /// <summary>One word for the result.</summary>
    public static string Result(this IStringLocalizer<InterfaceTexts> texts, Reception reception) =>
        reception.IsHeard ? texts["Received"] : texts["NotReceived"];

    /// <summary>The result in one or two words, for the small labels on the map.</summary>
    public static string OnMap(this IStringLocalizer<InterfaceTexts> texts, Reception reception) => reception.Miss switch
    {
        null => texts.Result(reception),
        MissReason.RadioOff => texts["MapOff"],
        MissReason.OutOfRange => texts["MapTooFar"],
        MissReason.NotRelayed => texts["NotReceived"],
        MissReason.UnprogrammedChannel or MissReason.DifferentFrequency or MissReason.DifferentTechnology
            or MissReason.DifferentTetraMode or MissReason.DifferentMode => texts["MapOtherChannel"],
        MissReason.AnotherRadio => texts["MapNotCalled"],
        MissReason.Transmitting or MissReason.InAnotherCall => texts["MapBusy"],
        _ => texts["MapSettings"],
    };

    public static string Reason(this IStringLocalizer<InterfaceTexts> texts, LabCall call, Reception reception) =>
        // An alarm has no voice.
        call.Signal.IsEmergency && reception.IsHeard ? texts["HearsAlarm"] : texts.Reason(reception);

    public static string Reason(this IStringLocalizer<InterfaceTexts> texts, Reception reception) => reception switch
    {
        { IsScrambled: true } => texts["HearsScrambled"],
        { IsHeard: true } => texts["HearsCall"],
        { Miss: MissReason.NotRelayed } => texts["MissNotRelayed"],
        { Miss: MissReason.RadioOff } => texts["MissRadioOff"],
        { Miss: MissReason.UnprogrammedChannel } => texts["MissUnprogrammedChannel"],
        { Miss: MissReason.DifferentTechnology } => texts["MissDifferentTechnology"],
        { Miss: MissReason.DifferentTetraMode } => texts["MissDifferentTetraMode"],
        { Miss: MissReason.NotRegistered } => texts["MissNotRegistered"],
        { Miss: MissReason.DifferentFrequency } => texts["MissDifferentFrequency"],
        { Miss: MissReason.OutOfRange } => texts["MissOutOfRange"],
        { Miss: MissReason.DifferentMode } => texts["MissDifferentMode"],
        { Miss: MissReason.DifferentBandwidth } => texts["MissDifferentBandwidth"],
        { Miss: MissReason.DifferentColorCode } => texts["MissDifferentColorCode"],
        { Miss: MissReason.DifferentTimeSlot } => texts["MissDifferentTimeSlot"],
        { Miss: MissReason.AnotherGroup } => texts["MissAnotherGroup"],
        { Miss: MissReason.AnotherRadio } => texts["MissAnotherRadio"],
        { Miss: MissReason.DifferentTone } => texts["MissDifferentTone"],
        { Miss: MissReason.UnknownPrivacyKey } => texts["MissUnknownPrivacyKey"],
        { Miss: MissReason.ClearVoiceIgnored } => texts["MissClearVoiceIgnored"],
        { Miss: MissReason.Transmitting } => texts["MissTransmitting"],
        { Miss: MissReason.InAnotherCall } => texts["MissInAnotherCall"],
        _ => throw new UnreachableException(),
    };

    /// <summary>The values behind the reason, and what the user can do.</summary>
    public static string Explanation(this IStringLocalizer<InterfaceTexts> texts, Reception reception)
    {
        var (sent, expected) = (reception.Sent, reception.Expected);
        return reception.Miss switch
        {
            null when reception.IsScrambled => texts["WhyScrambled"],
            null => texts["WhyReceived"],
            MissReason.NotRelayed => texts["WhyNotRelayed"],
            MissReason.RadioOff => texts["WhyRadioOff"],
            MissReason.UnprogrammedChannel => texts["WhyUnprogrammedChannel"],
            MissReason.DifferentTechnology => texts["WhyDifferentTechnology", Technology(sent), Technology(expected)],
            MissReason.DifferentTetraMode => texts["WhyDifferentTetraMode", NameOf(sent), NameOf(expected)],
            MissReason.NotRegistered => texts["WhyNotRegistered", sent!, expected!],
            MissReason.DifferentFrequency => texts["WhyDifferentFrequency", Megahertz(sent), Megahertz(expected)],
            MissReason.OutOfRange => texts["WhyOutOfRange"],
            MissReason.DifferentMode => texts["WhyDifferentMode", Mode(sent), Mode(expected)],
            MissReason.DifferentBandwidth => texts["WhyDifferentBandwidth", Kilohertz(sent), Kilohertz(expected)],
            MissReason.DifferentColorCode => texts["WhyDifferentColorCode", sent!, expected!],
            MissReason.DifferentTimeSlot => texts["WhyDifferentTimeSlot", sent!, expected!],
            MissReason.AnotherGroup => texts["WhyAnotherGroup", sent!],
            MissReason.AnotherRadio => texts["WhyAnotherRadio", sent!, expected!],
            MissReason.DifferentTone => texts["WhyDifferentTone", Tone(sent), Tone(expected)],
            MissReason.UnknownPrivacyKey when sent is PrivacyKeyId key => texts["WhyUnknownPrivacyKey", NameOf(key.Kind), key.Id],
            MissReason.ClearVoiceIgnored => texts["WhyClearVoiceIgnored"],
            MissReason.Transmitting => texts["WhyTransmitting"],
            MissReason.InAnotherCall => texts["WhyInAnotherCall"],
            _ => throw new UnreachableException(),
        };

        string Technology(object? value) => value is Engine.Models.Technology.Tetra ? "TETRA" : texts["DmrOrAnalogue"];

        string Megahertz(object? value) => texts["Megahertz", value!];

        string Kilohertz(object? value) => texts["Kilohertz", value!];

        string Mode(object? value) => value is ChannelType.Digital ? texts["DigitalMode"] : texts["AnalogueMode"];

        string Tone(object? value) => value switch
        {
            null => texts["NoTone"],
            string code => $"DPL {code}",
            _ => $"TPL {value:0.0}",
        };
    }
}
