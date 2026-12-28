using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Labs;

public class LabFileTests
{
    [Fact]
    public void A_saved_lab_opens_the_same()
    {
        var lab = new TestLab();
        foreach (var model in RadioModels.All)
        {
            lab.Lab.AddNewRadio("Radio {0}", model);
        }
        lab.Clock.Advance(Radio.StartUpTime);
        lab.Lab.Radios[1].Radio.SelectZone(1);
        lab.Lab.Radios[1].Radio.TurnChannelKnob(2);
        lab.Lab.Radios[2].Radio.TurnVolumeKnob(0);
        lab.Lab.Move(lab.Lab.Radios[3], new(1.5, 2));
        var json = LabFile.Of(lab.Lab).ToJson();

        var other = new TestLab();
        other.Add(9);
        other.Lab.Open(LabFile.Read(json).File!);

        Assert.Equal(json, LabFile.Of(other.Lab).ToJson());
        Assert.Equal(RadioModels.All.Count, other.Lab.Radios.Count);
        Assert.Equal(("Radio 2", 2), (other.Lab.Radios[1].Name, other.Lab.Radios[1].Radio.ChannelPosition));
        Assert.Same(other.Lab.Radios[1].Radio.Configuration.Zones[1], other.Lab.Radios[1].Radio.Zone);
        Assert.Equal(RadioState.Off, other.Lab.Radios[2].Radio.State);
        Assert.Equal(new(1.5, 2), other.Lab.Radios[3].Position);
    }

    [Theory]
    [InlineData("R7 with keypad", "R7")]
    [InlineData("R7 without keypad", "R7a")]
    public void A_lab_with_the_former_name_of_a_model_opens(string formerName, string name)
    {
        var lab = new TestLab();
        lab.Lab.AddNewRadio("Radio {0}", RadioModels.All.Single(model => model.Name == name));
        var json = JsonEditor.Change(LabFile.Of(lab.Lab).ToJson(), "radios[0].model", $"\"{formerName}\"");

        Assert.Equal(name, LabFile.Read(json).File!.Radios.Single().Model.Name);
    }

    [Theory]
    [InlineData("radios[0].name", "\"A name that is much too long for the lab\"", "radios[0].name", ProblemKind.TooLong)]
    [InlineData("radios[0].model", "\"DP9000\"", "radios[0].model", ProblemKind.NotAllowed)]
    [InlineData("radios[0].x", "21", "radios[0].x", ProblemKind.OutOfRange)]
    [InlineData("radios[0].zone", "9", "radios[0].zone", ProblemKind.OutOfRange)]
    [InlineData("radios[0].channel", "17", "radios[0].channel", ProblemKind.OutOfRange)]
    [InlineData("radios[0].configuration", null, "radios[0].configuration", ProblemKind.Missing)]
    [InlineData("radios[0].configuration.general.radioId", "0", "radios[0].configuration.general.radioId", ProblemKind.OutOfRange)]
    [InlineData("formatVersion", "2", "formatVersion", ProblemKind.UnsupportedVersion)]
    public void A_wrong_file_is_rejected_with_its_problem(string path, string? value, string problemPath, ProblemKind kind)
    {
        var lab = new TestLab();
        lab.Add(1);

        var (file, problems) = LabFile.Read(JsonEditor.Change(LabFile.Of(lab.Lab).ToJson(), path, value));

        Assert.Null(file);
        Assert.Equal((problemPath, kind), (problems[0].Path, problems[0].Kind));
    }
}
