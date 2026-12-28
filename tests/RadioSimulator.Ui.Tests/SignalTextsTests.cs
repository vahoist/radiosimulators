using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Ui.Radios;

namespace RadioSimulator.Ui.Tests;

public class SignalTextsTests
{
    [Fact]
    public void Every_light_and_tone_has_its_own_words()
    {
        var lights = from color in Enum.GetValues<LedColor>()
                     from pattern in Enum.GetValues<LedPattern>()
                     select TestTexts.Localizer.Light(color, pattern);

        AssertDifferent(lights);
        AssertDifferent(Enum.GetValues<RadioState>().Select(TestTexts.Localizer.Status));
        AssertDifferent(Enum.GetValues<LedState>().Select(TestTexts.Localizer.Meaning));
        AssertDifferent(Enum.GetValues<ChargerState>().Select(TestTexts.Localizer.Meaning));
        AssertDifferent(Enum.GetValues<RadioTone>().Select(TestTexts.Localizer.Meaning));
    }

    [Fact]
    public void Every_lasting_charger_signal_of_a_model_looks_different() =>
        Assert.All(RadioModels.All, model => AssertDifferent(model.Charger.Where(rule => rule.State != ChargerState.PoweringUp).Select(TestTexts.Localizer.Light)));

    private static void AssertDifferent(IEnumerable<string> texts)
    {
        var all = texts.ToList();
        Assert.Equal(all.Distinct(), all);
    }
}
