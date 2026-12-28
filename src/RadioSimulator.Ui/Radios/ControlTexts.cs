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
