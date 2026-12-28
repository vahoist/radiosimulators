using System.Diagnostics;
using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Configuration;

/// <summary>Explains what is wrong in a configuration file and how to fix it.</summary>
public static class ProblemTexts
{
    public static string Describe(this IStringLocalizer<InterfaceTexts> texts, ConfigurationProblem problem) => problem.Kind switch
    {
        ProblemKind.NotJson => texts["ProblemNotJson", problem.Details],
        ProblemKind.UnsupportedVersion => texts["ProblemUnsupportedVersion", problem.Details],
        ProblemKind.Missing => texts["ProblemMissing"],
        ProblemKind.UnknownField => texts["ProblemUnknownField"],
        ProblemKind.TextExpected => texts["ProblemTextExpected"],
        ProblemKind.NumberExpected => texts["ProblemNumberExpected"],
        ProblemKind.YesOrNoExpected => texts["ProblemYesOrNoExpected"],
        ProblemKind.ListExpected => texts["ProblemListExpected"],
        ProblemKind.ObjectExpected => texts["ProblemObjectExpected"],
        ProblemKind.OutOfRange => texts["ProblemOutOfRange", problem.Details],
        ProblemKind.NotInSteps => texts["ProblemNotInSteps", problem.Details],
        ProblemKind.NotAllowed => texts["ProblemNotAllowed", problem.Details],
        ProblemKind.TooLong => texts["ProblemTooLong", problem.Details],
        ProblemKind.Duplicate => texts["ProblemDuplicate", problem.Details],
        ProblemKind.NotFound => texts["ProblemNotFound", problem.Details],
        ProblemKind.GroupCallExpected => texts["ProblemGroupCallExpected", problem.Details],
        ProblemKind.FourDigitsExpected => texts["ProblemFourDigitsExpected"],
        ProblemKind.EightDigitsExpected => texts["ProblemEightDigitsExpected"],
        ProblemKind.TetraOnly => texts["ProblemTetraOnly"],
        ProblemKind.NotOnTetra => texts["ProblemNotOnTetra"],
        ProblemKind.DmoOnly => texts["ProblemDmoOnly"],
        ProblemKind.OneModePerFolder => texts["ProblemOneModePerFolder"],
        ProblemKind.DigitalOnly => texts["ProblemDigitalOnly"],
        ProblemKind.AnalogOnly => texts["ProblemAnalogOnly"],
        ProblemKind.TalkaroundNeedsTwoFrequencies => texts["ProblemTalkaroundNeedsTwoFrequencies"],
        ProblemKind.NotOnReceiveOnly => texts["ProblemNotOnReceiveOnly"],
        ProblemKind.NotOnThisModel => texts["ProblemNotOnThisModel"],
        ProblemKind.TooMany => texts["ProblemTooMany", problem.Details],
        ProblemKind.OutOfBand => texts["ProblemOutOfBand", problem.Details],
        ProblemKind.SideButtonDigitsExpected => texts["ProblemSideButtonDigitsExpected"],
        ProblemKind.BasicPrivacyOnly => texts["ProblemBasicPrivacyOnly"],
        ProblemKind.EnhancedPrivacyOnly => texts["ProblemEnhancedPrivacyOnly"],
        ProblemKind.PrivacyTypeNeeded => texts["ProblemPrivacyTypeNeeded"],
        ProblemKind.HexKeyExpected => texts["ProblemHexKeyExpected"],
        ProblemKind.LongHexKeyExpected => texts["ProblemLongHexKeyExpected"],
        ProblemKind.OnePrivacyOnly => texts["ProblemOnePrivacyOnly"],
        ProblemKind.RasKeyExpected => texts["ProblemRasKeyExpected"],
        ProblemKind.RasOnly => texts["ProblemRasOnly"],
        ProblemKind.OctalCodeExpected => texts["ProblemOctalCodeExpected"],
        ProblemKind.LongerThanInactivityTimer => texts["ProblemLongerThanInactivityTimer", problem.Details],
        ProblemKind.ToneOrCode => texts["ProblemToneOrCode"],
        _ => throw new UnreachableException(),
    };
}
