namespace RadioSimulator.Engine.Configuration;

/// <summary>One thing to fix in a file.</summary>
/// <param name="Path">Where it is, for example <c>zones[0].channels[2].colorCode</c>.</param>
/// <param name="Details">Values for the message, in the order that <see cref="ProblemKind"/> lists.</param>
public sealed record ConfigurationProblem(string Path, ProblemKind Kind, params object[] Details)
{
    public bool Equals(ConfigurationProblem? other) =>
        other is not null && Path == other.Path && Kind == other.Kind && Details.SequenceEqual(other.Details);

    public override int GetHashCode() => HashCode.Combine(Path, Kind);
}

public enum ProblemKind
{
    /// <summary>The file isn't valid JSON. Details: line number.</summary>
    NotJson,

    /// <summary>Details: supported version.</summary>
    UnsupportedVersion,

    Missing,

    /// <summary>The field name isn't part of the format.</summary>
    UnknownField,

    TextExpected,
    NumberExpected,
    YesOrNoExpected,
    ListExpected,
    ObjectExpected,

    /// <summary>Details: smallest value, largest value.</summary>
    OutOfRange,

    /// <summary>Details: smallest value, largest value, step.</summary>
    NotInSteps,

    /// <summary>Details: allowed values, separated by commas.</summary>
    NotAllowed,

    /// <summary>Details: largest number of characters.</summary>
    TooLong,

    /// <summary>Details: the repeated name.</summary>
    Duplicate,

    /// <summary>The name refers to something that isn't in the file. Details: the name.</summary>
    NotFound,

    /// <summary>An RX group list and a talk group need a group call. Details: the contact's name.</summary>
    GroupCallExpected,

    /// <summary>The password must be four digits.</summary>
    FourDigitsExpected,

    /// <summary>The PUK must be eight digits.</summary>
    EightDigitsExpected,

    /// <summary>The setting works only on a digital channel.</summary>
    DigitalOnly,

    /// <summary>The setting works only on an analogue channel.</summary>
    AnalogOnly,

    /// <summary>The setting belongs to a TETRA talk group, and not to a channel.</summary>
    TetraOnly,

    /// <summary>A TETRA talk group doesn't have this setting.</summary>
    NotOnTetra,

    /// <summary>Only a talk group for DMO has its own frequency.</summary>
    DmoOnly,

    /// <summary>All talk groups of a folder have the same mode, TMO or DMO.</summary>
    OneModePerFolder,

    /// <summary>The setting works only with Basic Privacy.</summary>
    BasicPrivacyOnly,

    /// <summary>The setting works only with Enhanced Privacy.</summary>
    EnhancedPrivacyOnly,

    /// <summary>A channel uses privacy, but the radio's Privacy Type is None.</summary>
    PrivacyTypeNeeded,

    /// <summary>A key value has up to ten hexadecimal digits, from 1 to FFFFFFFFFE.</summary>
    HexKeyExpected,

    /// <summary>A symmetric key has up to 64 hexadecimal digits, but not all of them 0 or F.</summary>
    LongHexKeyExpected,

    /// <summary>Symmetric keys don't work together with Basic Privacy, or on a channel with Privacy.</summary>
    OnePrivacyOnly,

    /// <summary>A RAS key has 6 to 24 letters, digits or the signs - _ $ #.</summary>
    RasKeyExpected,

    /// <summary>The setting works only while Restricted Access to System is on.</summary>
    RasOnly,

    /// <summary>A DPL code has three octal digits.</summary>
    OctalCodeExpected,

    /// <summary>A repeater can't stop transmitting before the hang time of a call ends. Details: Subscriber Inactivity Timer in ms.</summary>
    LongerThanInactivityTimer,

    /// <summary>A channel can use a TPL tone or a DPL code, but not both.</summary>
    ToneOrCode,

    /// <summary>Talkaround needs different receive and transmit frequencies.</summary>
    TalkaroundNeedsTwoFrequencies,

    /// <summary>The setting has no effect on a channel that only receives.</summary>
    NotOnReceiveOnly,

    /// <summary>The radio model doesn't have this button or function.</summary>
    NotOnThisModel,

    /// <summary>The radio model has room for fewer items. Details: largest number of items.</summary>
    TooMany,

    /// <summary>The radio doesn't work on this frequency. Details: the ranges in MHz.</summary>
    OutOfBand,

    /// <summary>After the first digit, the radio's side buttons give only the digits 1, 2 and 3.</summary>
    SideButtonDigitsExpected,
}
