using RadioSimulator.Engine.Models;

namespace RadioSimulator.Ui.Radios;

internal static class Signals
{
    /// <summary>The style that gives a light its colour and pattern. A dark light has none.</summary>
    public static string CssClass(LedRule? rule) => rule is null
        ? ""
        : $"led-{rule.Color.ToString().ToLowerInvariant()} led-{rule.Pattern.ToString().ToLowerInvariant()}";
}
