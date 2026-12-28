using RadioSimulator.Engine.Models;

namespace RadioSimulator.Ui.Radios;

internal static class Signals
{
    /// <summary>The style that gives a light its colour and pattern. A dark light has none.</summary>
    public static string CssClass(LedRule? rule) => rule is null
        ? ""
        : CssClass(rule.Color, rule.Pattern);

    public static string CssClass(ChargerRule rule) => rule.OtherColor is { } other
        ? $"led-{NameOf(rule.Color)} led-then-{NameOf(other)}"
        : CssClass(rule.Color, rule.Pattern);

    private static string CssClass(LedColor color, LedPattern pattern) => $"led-{NameOf(color)} led-{NameOf(pattern)}";

    private static string NameOf<T>(T value) where T : struct, Enum => value.ToString().ToLowerInvariant();
}
