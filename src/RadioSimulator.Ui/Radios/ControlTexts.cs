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
    /// <summary>The name of the knob for the channels. On a TETRA radio it selects talk groups.</summary>
    public static string ChannelKnob(this IStringLocalizer<InterfaceTexts> texts, RadioModel model) =>
        model.Technology == Technology.Tetra ? texts["TalkGroupKnob"] : texts["ChannelKnob"];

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
        model.PowerKey is { SwitchesOff: KeyPress.ShortPress } ? texts["PowerButtonHoldForOn"] : texts["PowerButton"];

    /// <summary>How to switch on a radio that is off.</summary>
    public static string SwitchOnHint(this IStringLocalizer<InterfaceTexts> texts, RadioModel model) => model.PowerKey switch
    {
        null => texts["TurnOnHint"],
        { SwitchesOff: KeyPress.ShortPress } => texts["HoldPowerButtonHint"],
        { Control: ControlKind.Power } => texts["PressPowerButtonHint"],
        _ => texts["HoldPowerKeyHint"],
    };

    /// <param name="LongPress">Null when a long press does the same as a short one.</param>
    public sealed record PartRow(RadioPart Part, string Name, string ShortPress, string? LongPress = null);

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
                    kind == model.PowerKey?.Control ? texts["PowerOnOff"] : texts.Name(functions.LongPress));
            }
        }

        PartRow? fixedUse = part switch
        {
            RadioPart.Power => new(part, texts.PowerButton(model), texts["PowerOnOff"]),
            RadioPart.VolumeKnob => new(part, texts["VolumeKnob"], texts["VolumeKnobHint"]),
            RadioPart.SmartKnob => new(part, texts.SmartKnob(model), texts.SmartKnobHint(model)),
            RadioPart.ChannelKnob => new(part, texts.ChannelKnob(model), texts["ChannelKnobHint"]),
            RadioPart.Ptt => new(part, texts["Ptt"], texts["HoldToTalk"]),
            RadioPart.MenuOk => new(part, texts["KeyMenuOk"], texts["MenuOkUse"]),
            RadioPart.Arrows => new(part, texts["ArrowKeys"], texts["ArrowKeysUse"]),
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
        ProgrammableButton.Left => texts["KeyLeft"],
        ProgrammableButton.Right => texts["KeyRight"],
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
        ButtonFunction.SelectMode => texts["FunctionSelectMode"],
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
        TransmitBlock.NetworkBusy => texts["BlockNetworkBusy"],
        TransmitBlock.NoNetwork => texts["BlockNoNetwork"],
        _ => throw new UnreachableException(),
    };
}
