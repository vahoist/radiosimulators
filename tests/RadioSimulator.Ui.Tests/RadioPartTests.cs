using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Ui.Radios;

namespace RadioSimulator.Ui.Tests;

public class RadioPartTests
{
    [Fact]
    public void Numbers_follow_the_parts_that_a_radio_has()
    {
        Assert.Equal([RadioPart.VolumeKnob, RadioPart.ChannelKnob, RadioPart.Emergency, RadioPart.Side1, RadioPart.Ptt, RadioPart.Side2, RadioPart.Side3], RadioParts.Of(Model("DP4400e")));
        Assert.Equal(4, RadioParts.NumberOf(Model("DP4400e"), RadioPart.Side1));
        Assert.Throws<ArgumentException>(() => RadioParts.NumberOf(Model("DP4400e"), RadioPart.NumberKeys));
    }

    [Fact]
    public void Every_control_of_every_model_has_a_number() =>
        Assert.All(RadioModels.All, model => Assert.All(
            model.Controls.Where(control => control.Kind != ControlKind.MenuKeys),
            control => Assert.InRange(RadioParts.NumberOf(model, RadioParts.PartOf(control.Kind)), 1, 20)));

    [Fact]
    public void The_table_explains_every_number_of_every_model() =>
        Assert.All(RadioModels.All, model =>
        {
            using var radio = RadioOf(model);

            Assert.Equal(RadioParts.Of(model), TestTexts.Localizer.RowsOf(radio).Select(row => row.Part).Distinct());
        });

    [Fact]
    public void A_hint_says_what_each_press_of_a_button_does()
    {
        using var radio = RadioOf(Model("DP4400e"));
        var functions = radio.Configuration.Buttons.Functions[ProgrammableButton.Side2];
        Assert.NotEqual(functions.ShortPress, functions.LongPress);
        var texts = TestTexts.Localizer;

        var hint = new ButtonHints(texts).Of(radio, RadioPart.Side2, null, ProgrammableButton.Side2);

        Assert.Equal(texts.Name(ProgrammableButton.Side2), hint.Name);
        Assert.Equal(2, hint.Text.Split('\n').Length);
        Assert.Contains(texts.Name(functions.ShortPress), hint.Text);
        Assert.Contains(texts.Name(functions.LongPress), hint.Text);
        Assert.DoesNotContain('\n', new ButtonHints(texts).Of(radio, RadioPart.Ptt, null, null).Text);
    }

    [Fact]
    public void Every_part_of_every_model_has_a_hint() =>
        Assert.All(RadioModels.All, model =>
        {
            using var radio = RadioOf(model);
            var hints = new ButtonHints(TestTexts.Localizer);
            Assert.All(RadioParts.Of(model), part =>
            {
                ProgrammableButton? button = Enum.TryParse<ProgrammableButton>(part.ToString(), out var same) ? same : null;
                var hint = hints.Of(radio, part, null, button);
                Assert.NotEmpty(hint.Name);
                Assert.NotEmpty(hint.Text);
            });
        });

    private static Radio RadioOf(RadioModel model) => new(
        model, Codeplug.Read(SampleConfigurations.Read(Codeplug.SamplesFor(model)[0]), model).Codeplug!.Configuration, TimeProvider.System);

    private static RadioModel Model(string name) => RadioModels.All.Single(model => model.Name == name);
}
