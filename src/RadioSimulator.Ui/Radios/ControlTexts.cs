using System.Diagnostics;
using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Radios;

/// <summary>Names the buttons and their functions, and says why the user can't talk.</summary>
public static class ControlTexts
{
    /// <summary>The name of the one knob for the volume and the channels.</summary>
    public static string SmartKnob(this IStringLocalizer<InterfaceTexts> texts, RadioModel model) =>
        IsHeldForChannels(model) ? texts["VolumeChannelKnob"] : texts["SmartKnob"];

    public static string SmartKnobHint(this IStringLocalizer<InterfaceTexts> texts, RadioModel model) =>
        IsHeldForChannels(model) ? texts["VolumeChannelKnobHint"] : texts["SmartKnobHint"];

    public static string SmartKnobPress(this IStringLocalizer<InterfaceTexts> texts, RadioModel model) =>
        IsHeldForChannels(model) ? texts["VolumeChannelKnobPress"] : texts["SmartKnobPress"];

    private static bool IsHeldForChannels(RadioModel model) => model.SmartKnob is { ChannelsAfter: KnobPress.Hold };

    /// <summary>The key that only switches the radio, with what it needs.</summary>
    public static string PowerButton(this IStringLocalizer<InterfaceTexts> texts, RadioModel model) =>
        model.PowerKey switch
        {
            { SwitchesOff: KeyPress.ShortPress } => texts["PowerButtonHoldForOn"],
            { SwitchesOn: KeyPress.LongPress } => texts["PowerButtonHold"],
            _ => texts["PowerButton"],
        };

    /// <summary>How to switch on a radio that is off.</summary>
    public static string SwitchOnHint(this IStringLocalizer<InterfaceTexts> texts, RadioModel model) => model.PowerKey switch
    {
        null => texts["TurnOnHint"],
        { SwitchesOff: KeyPress.ShortPress } => texts["HoldPowerButtonHint"],
        { Control: ControlKind.Power, SwitchesOn: KeyPress.ShortPress } => texts["PressPowerButtonHint"],
        { Control: ControlKind.Power } => texts["HoldPowerButtonForBothHint"],
        _ => texts["HoldPowerKeyHint"],
    };

    /// <param name="LongPress">Null when a long press does the same as a short one.</param>
    /// <param name="Button">The button of the settings, or null for a part whose use never changes.</param>
    public sealed record PartRow(RadioPart Part, string Name, string ShortPress, string? LongPress = null, ProgrammableButton? Button = null);

    /// <summary>What one button or knob does, for the hint next to it. It has a line for each kind of press.</summary>
    /// <param name="button">The button of the settings that a key works as, or null.</param>
    public static string HintOf(this IStringLocalizer<InterfaceTexts> texts, Radio radio, RadioPart part, ProgrammableButton? button) => string.Join("\n",
        texts.RowsOf(radio, part).Where(row => row.Button is null || row.Button == button).SelectMany(row => row.LongPress is null || row.LongPress == row.ShortPress
            ? (string[])[row.ShortPress]
            : [$"{texts["ShortPress"]}: {row.ShortPress}", $"{texts["LongPress", radio.Configuration.Buttons.LongPress.TotalSeconds]}: {row.LongPress}"]));

    /// <summary>The name of a part that has no label of its own in the drawing.</summary>
    public static string NameOf(this IStringLocalizer<InterfaceTexts> texts, Radio radio, RadioPart part) => texts.RowsOf(radio, part).First().Name;

    /// <summary>What each numbered part of a radio does, with the functions of its settings.</summary>
    public static IEnumerable<PartRow> RowsOf(this IStringLocalizer<InterfaceTexts> texts, Radio radio) =>
        RadioParts.Of(radio.Model).SelectMany(part => texts.RowsOf(radio, part));

    private static IEnumerable<PartRow> RowsOf(this IStringLocalizer<InterfaceTexts> texts, Radio radio, RadioPart part)
    {
        var model = radio.Model;
        foreach (var (button, functions) in radio.Configuration.Buttons.Functions)
        {
            var kind = Enum.Parse<ControlKind>(button.ToString());
            if (RadioParts.PartOf(kind) == part && model.Controls.FirstOrDefault(control => control.Kind == kind) is { } control)
            {
                yield return new(part, texts.Name(button) + (control.Label is { } label ? $" ({label})" : ""), texts.Name(functions.ShortPress),
                    kind == model.PowerKey?.Control ? texts["PowerOnOff"] : texts.Name(functions.LongPress), button);
            }
        }

        PartRow? fixedUse = part switch
        {
            RadioPart.Power => new(part, texts.PowerButton(model), texts["PowerOnOff"]),
            RadioPart.VolumeKnob => new(part, texts["VolumeKnob"], texts["VolumeKnobHint"]),
            RadioPart.SmartKnob => new(part, texts.SmartKnob(model), texts.SmartKnobHint(model)),
            RadioPart.ChannelKnob => new(part, texts["ChannelKnob"], texts["ChannelKnobHint"]),
            RadioPart.Ptt => new(part, texts["Ptt"], texts["HoldToTalk"]),
            RadioPart.MenuOk => new(part, texts["KeyMenuOk"], texts["MenuOkUse"]),
            RadioPart.Arrows => new(part, texts["ArrowKeys"], model.Has(ControlKind.ChannelKeys) ? texts["ArrowKeysChannelUse"] : texts["ArrowKeysUse"]),
            RadioPart.Back => new(part, texts["KeyBackOnly"], texts["BackUse"], texts["EndUse"]),
            RadioPart.End => new(part, IsHomeKey(model) ? texts["KeyHome"] : texts["KeyEnd"], texts["EndUse"]),
            RadioPart.NumberKeys => new(part, texts["NumberKeys"], texts["NumberKeysUse"]),
            _ => null,
        };
        if (fixedUse is not null)
        {
            yield return fixedUse;
        }
    }

    private static bool IsHomeKey(RadioModel model) => model.Controls.Any(control => control is { Kind: ControlKind.EndKey, Label: "Home" });

    public static string Name(this IStringLocalizer<InterfaceTexts> texts, ProgrammableButton button) => button switch
    {
        ProgrammableButton.Side1 => texts["Side1"],
        ProgrammableButton.Side2 => texts["Side2"],
        ProgrammableButton.Side3 => texts["Side3"],
        ProgrammableButton.Emergency => texts["EmergencyButton"],
        ProgrammableButton.P1 => texts["FrontButton1"],
        ProgrammableButton.P2 => texts["FrontButton2"],
        ProgrammableButton.P3 => texts["FrontButton3"],
        ProgrammableButton.P4 => texts["FrontButton4"],
        ProgrammableButton.P5 => texts["FrontButton5"],
        ProgrammableButton.P6 => texts["FrontButton6"],
        ProgrammableButton.Up => texts["KeyUp"],
        ProgrammableButton.Down => texts["KeyDown"],
        _ => throw new UnreachableException(),
    };

    public static string Name(this IStringLocalizer<InterfaceTexts> texts, ButtonFunction function) => function switch
    {
        ButtonFunction.Unassigned => texts["FunctionUnassigned"],
        ButtonFunction.AllAlertTones => texts["FunctionAllAlertTones"],
        ButtonFunction.BatteryIndicator => texts["FunctionBatteryIndicator"],
        ButtonFunction.ChannelAnnouncement => texts["FunctionChannelAnnouncement"],
        ButtonFunction.ChannelDown => texts["FunctionChannelDown"],
        ButtonFunction.ChannelUp => texts["FunctionChannelUp"],
        ButtonFunction.Contacts => texts["FunctionContacts"],
        ButtonFunction.EmergencyOff => texts["FunctionEmergencyOff"],
        ButtonFunction.EmergencyOn => texts["FunctionEmergencyOn"],
        ButtonFunction.HighLowPower => texts["FunctionHighLowPower"],
        ButtonFunction.KeypadLock => texts["FunctionKeypadLock"],
        ButtonFunction.Monitor => texts["FunctionMonitor"],
        ButtonFunction.RepeaterTalkaround => texts["FunctionRepeaterTalkaround"],
        ButtonFunction.Scan => texts["FunctionScan"],
        ButtonFunction.TightNormalSquelch => texts["FunctionTightNormalSquelch"],
        ButtonFunction.VoiceAnnouncement => texts["FunctionVoiceAnnouncement"],
        ButtonFunction.ZoneDown => texts["FunctionZoneDown"],
        ButtonFunction.ZoneSelection => texts["FunctionZoneSelection"],
        ButtonFunction.ZoneToggle => texts["FunctionZoneToggle"],
        ButtonFunction.ZoneUp => texts["FunctionZoneUp"],
        _ => throw new UnreachableException(),
    };

    public static string Name(this IStringLocalizer<InterfaceTexts> texts, BatteryLevel level) => level switch
    {
        BatteryLevel.High => texts["BatteryFull"],
        BatteryLevel.Fair => texts["BatteryMedium"],
        BatteryLevel.Low => texts["BatteryLow"],
        _ => throw new UnreachableException(),
    };

    public static string Reason(this IStringLocalizer<InterfaceTexts> texts, TransmitBlock block) => block switch
    {
        TransmitBlock.UnprogrammedChannel => texts["BlockUnprogrammedChannel"],
        TransmitBlock.ReceiveOnlyChannel => texts["BlockReceiveOnlyChannel"],
        TransmitBlock.NoContact => texts["BlockNoContact"],
        TransmitBlock.RekeyDelay => texts["BlockRekeyDelay"],
        TransmitBlock.ChannelBusy => texts["BlockChannelBusy"],
        TransmitBlock.SlotBusy => texts["BlockSlotBusy"],
        TransmitBlock.NoRepeater => texts["BlockNoRepeater"],
        _ => throw new UnreachableException(),
    };
}
