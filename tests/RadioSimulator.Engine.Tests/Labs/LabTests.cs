using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Labs;

public class LabTests
{
    [Fact]
    public void New_radios_of_every_model_hear_each_other()
    {
        var lab = new TestLab();
        var radios = RadioModels.All.Select(model => lab.Lab.AddNewRadio("Radio {0}", model)).ToList();
        lab.Clock.Advance(Radio.StartUpTime);

        radios[0].Talk();

        Assert.Equal(["Radio 1", "Radio 2", "Radio 3", "Radio 4"], radios.Select(radio => radio.Name));
        Assert.All(radios.Skip(1), radio => Assert.Equal(RadioState.Receiving, radio.Radio.State));
    }

    [Fact]
    public void A_new_radio_takes_a_free_name_and_id()
    {
        var lab = new TestLab();
        var model = TestLab.ModelOf("DP4400e");
        var first = lab.Lab.AddNewRadio("Radio {0}", model);
        lab.Lab.AddNewRadio("Radio {0}", model);

        lab.Lab.Remove(first);
        var third = lab.Lab.AddNewRadio("Radio {0}", model);

        Assert.Equal(("Radio 1", 1), (third.Name, third.Radio.Configuration.General.RadioId));
        Assert.NotEqual(first.Id, third.Id);
    }

    [Fact]
    public void A_radio_stays_on_the_map()
    {
        var lab = new TestLab();
        var radio = lab.Add(1);

        lab.Lab.Move(radio, new(-5, 100));

        Assert.Equal(new(0, Lab.MapSize.Y), radio.Position);
    }
}
