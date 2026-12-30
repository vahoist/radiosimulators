using System.Globalization;
using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Radios;

/// <param name="Text">What the button does, with a line for each kind of press.</param>
public sealed record ButtonHint(string Name, string Text);

/// <summary>The hints of a drawing. It is drawn again after every change of the radio, so the texts are kept.</summary>
public sealed class ButtonHints(IStringLocalizer<InterfaceTexts> texts)
{
    private readonly Dictionary<(RadioPart, string?, ProgrammableButton?), ButtonHint> _hints = [];
    private (Radio?, CultureInfo?) _source;

    /// <param name="label">The name of the button in the drawing, or null for the name of its part.</param>
    public ButtonHint Of(Radio radio, RadioPart part, string? label, ProgrammableButton? button)
    {
        // New settings come with a new radio.
        if (_source != (radio, CultureInfo.CurrentUICulture))
        {
            _source = (radio, CultureInfo.CurrentUICulture);
            _hints.Clear();
        }
        if (!_hints.TryGetValue((part, label, button), out var hint))
        {
            _hints[(part, label, button)] = hint = new(label ?? texts.NameOf(radio, part), texts.HintOf(radio, part, button));
        }
        return hint;
    }
}
