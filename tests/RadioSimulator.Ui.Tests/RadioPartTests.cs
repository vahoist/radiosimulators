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
            var sample = Codeplug.SamplesFor(model)[0];
            var configuration = Codeplug.Read(SampleConfigurations.Read(sample), model).Codeplug!.Configuration;
            using var radio = new Radio(model, configuration, TimeProvider.System);

            Assert.Equal(RadioParts.Of(model), TestTexts.Localizer.RowsOf(radio).Select(row => row.Part).Distinct());
        });

    private static RadioModel Model(string name) => RadioModels.All.Single(model => model.Name == name);
}
