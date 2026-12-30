using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Labs;

public class LabTests
{
    [Fact]
    public void New_stations_keep_apart_and_the_first_radios_hear_each_other()
    {
        var lab = new TestLab();
        for (var count = 0; count < Lab.MaxRadios; count++)
        {
            lab.Lab.AddNewRadio(RadioModels.All[0]);
        }
        for (var count = 0; count < Lab.MaxRepeaters; count++)
        {
            lab.Lab.AddNewRepeater("Repeater {0}");
        }

        var places = lab.Lab.Stations.Select(station => station.Position).ToList();
        Assert.All(places, place => Assert.All(places.Where(other => other != place), other =>
            Assert.True(Math.Abs(other.X - place.X) >= 2.5 || Math.Abs(other.Y - place.Y) >= 1.5)));
        Assert.Equal(places.Count, places.Distinct().Count());
        var range = Lab.RangeOf(lab.Lab.Radios[0]);
        Assert.All(places.Take(3), place => Assert.All(places.Take(3), other => Assert.True(place.DistanceTo(other) <= range)));

        lab.Lab.Remove(lab.Lab.Radios[4]);
        Assert.Equal(places[4], lab.Lab.AddNewRadio(RadioModels.All[0]).Position);
    }

    [Fact]
    public void New_radios_of_every_model_hear_each_other()
    {
        var lab = new TestLab();
        var radios = RadioModels.All.Select(model => lab.Lab.AddNewRadio(model)).ToList();
        lab.Clock.Advance(Radio.StartUpTime);

        radios[0].Talk();

        Assert.Equal(Enumerable.Range(1, radios.Count).Select(number => $"Student {number}"), radios.Select(radio => radio.Name));
        Assert.All(radios.Skip(1), radio => Assert.Equal(RadioState.Receiving, radio.Radio.State));
    }

    [Fact]
    public void A_new_radio_takes_a_free_name_and_id()
    {
        var lab = new TestLab();
        var model = TestLab.ModelOf("DP4400e");
        var first = lab.Lab.AddNewRadio(model);
        lab.Lab.AddNewRadio(model);

        lab.Lab.Remove(first);
        var third = lab.Lab.AddNewRadio(model);

        Assert.Equal(("Student 1", 1), (third.Name, third.Radio.Configuration.General.RadioId));
        Assert.NotEqual(first.Id, third.Id);
    }

    [Fact]
    public void The_name_of_a_radio_is_its_alias_and_radios_with_the_same_one_differ()
    {
        var lab = new TestLab();
        var (first, second) = (lab.Add(1), lab.Add(2));
        Assert.Equal(["Student 1", "Student 2"], lab.Lab.Radios.Select(radio => radio.Name));

        lab.Lab.Program(second, TestLab.Codeplug("DP4400e", "student-1.json", ("general.radioId", "7")));
        Assert.Equal(["Student 1 (ID 1)", "Student 1 (ID 7)"], lab.Lab.Radios.Select(radio => radio.Name));

        lab.Lab.Program(second, first.Codeplug);
        Assert.Equal(["Student 1 (ID 1, 1)", "Student 1 (ID 1, 2)"], lab.Lab.Radios.Select(radio => radio.Name));

        lab.Lab.Remove(first);
        Assert.Equal("Student 1", second.Name);
    }

    [Fact]
    public void A_radio_stays_on_the_map()
    {
        var lab = new TestLab();
        var radio = lab.Add(1);

        lab.Lab.Move(radio, new(-500, 100));

        Assert.Equal(new(Lab.MapStart.X, Lab.MapEnd.Y), radio.Position);
    }
}
