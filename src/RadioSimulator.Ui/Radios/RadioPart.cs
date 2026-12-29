using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Ui.Radios;

/// <summary>A knob, button or group of keys that has one number in the drawing. They are numbered in this order.</summary>
public enum RadioPart
{
    Power,
    VolumeKnob,
    SmartKnob,
    ChannelKnob,
    Emergency,
    Side1,
    Ptt,
    Side2,
    Side3,
    P1,
    P2,
    P3,
    P4,
    P5,
    P6,
    MenuOk,
    Arrows,
    Back,
    End,
    NumberKeys,
}

/// <summary>Gives the parts of a radio the numbers that the drawing and the table of buttons share.</summary>
public static class RadioParts
{
    public static IReadOnlyList<RadioPart> Of(RadioModel model) => [.. Enum.GetValues<RadioPart>().Where(part => model.Has(ControlOf(part)))];

    /// <summary>From 1, without gaps.</summary>
    public static int NumberOf(RadioModel model, RadioPart part)
    {
        var index = Of(model).ToList().IndexOf(part);
        return index >= 0 ? index + 1 : throw new ArgumentException($"The {model.Name} has no {part}.", nameof(part));
    }

    public static RadioPart PartOf(ControlKind control) => control switch
    {
        ControlKind.Up or ControlKind.Down or ControlKind.Left or ControlKind.Right or ControlKind.ChannelKeys => RadioPart.Arrows,
        ControlKind.EndKey => RadioPart.End,
        ControlKind.Keypad => RadioPart.NumberKeys,
        ControlKind.MenuKeys => throw new ArgumentException("The menu keys are several parts.", nameof(control)),
        _ => Enum.Parse<RadioPart>(control.ToString()),
    };

    public static RadioPart PartOf(RadioKey key) => key switch
    {
        <= RadioKey.Hash => RadioPart.NumberKeys,
        RadioKey.MenuOk => RadioPart.MenuOk,
        RadioKey.Back => RadioPart.Back,
        RadioKey.End => RadioPart.End,
        _ => RadioPart.Arrows,
    };

    private static ControlKind ControlOf(RadioPart part) => part switch
    {
        RadioPart.MenuOk or RadioPart.Arrows or RadioPart.Back => ControlKind.MenuKeys,
        RadioPart.End => ControlKind.EndKey,
        RadioPart.NumberKeys => ControlKind.Keypad,
        _ => Enum.Parse<ControlKind>(part.ToString()),
    };
}
