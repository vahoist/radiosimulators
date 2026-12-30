using System.Text.Json.Nodes;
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
            lab.Lab.AddNewRadio(model);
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
        Assert.Equal(RadioModels.All.Count, other.Lab.Devices.OfType<LabRadio>().Count());
        Assert.Equal(("Student 2", 2), (other.Lab.Radios[1].Name, other.Lab.Radios[1].Radio.ChannelPosition));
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
        lab.Lab.AddNewRadio(RadioModels.All.Single(model => model.Name == name));
        var json = JsonEditor.Change(LabFile.Of(lab.Lab).ToJson(), "radios[0].model", $"\"{formerName}\"");

        Assert.Equal(name, LabFile.Read(json).File!.Radios.Single().Model.Name);
    }

    [Theory]
    [InlineData("\"Radio 1\"")]
    [InlineData(null)]
    public void The_former_name_of_a_radio_gives_way_to_its_alias(string? name)
    {
        var lab = new TestLab();
        lab.Add(5);
        var json = LabFile.Of(lab.Lab).ToJson();
        Assert.Contains("\"name\": \"Student 5\"", json);

        var other = new TestLab();
        other.Lab.Open(LabFile.Read(JsonEditor.Change(json, "radios[0].name", name)).File!);

        Assert.Equal("Student 5", other.Lab.Radios.Single().Name);
    }

    [Fact]
    public void A_lab_with_removed_devices_opens_without_them()
    {
        var lab = new TestLab();
        for (var count = 0; count < Lab.MaxRadios; count++)
        {
            lab.Lab.AddNewRadio(RadioModels.All[0]);
        }
        lab.Lab.AddNewRepeater("Repeater {0}");
        var kept = LabFile.Of(lab.Lab).ToJson();
        var json = JsonNode.Parse(kept)!;
        var radios = json["radios"]!.AsArray();
        // The settings of a removed radio have fields that the reader no longer knows.
        radios.Insert(0, JsonNode.Parse("""{ "name": "Guard", "model": "PD505", "x": 1, "y": 2, "volume": 5, "configuration": { "formatVersion": 1 } }"""));
        radios.Insert(3, JsonNode.Parse("""{ "name": "Driver", "model": "PT580H Plus", "x": 3, "y": 2, "volume": 5, "configuration": { "tetra": { "mcc": 1 } } }"""));
        json["baseStations"] = JsonNode.Parse("""[{ "name": "Mast", "x": 4, "y": 4, "isOn": true, "configuration": { "carrier": {} } }]""");

        var (file, problems) = LabFile.Read(json.ToJsonString());

        Assert.Empty(problems);
        Assert.Equal(["Guard", "Driver", "Mast"], file!.RemovedDevices);
        var other = new TestLab();
        other.Lab.Open(file);
        Assert.Equal(kept, LabFile.Of(other.Lab).ToJson());
        Assert.Empty(LabFile.Read(kept).File!.RemovedDevices);
    }

    [Theory]
    [InlineData("radios[0].model", "\"DP9000\"", "radios[0].model", ProblemKind.NotAllowed)]
    [InlineData("radios[0].x", "71", "radios[0].x", ProblemKind.OutOfRange)]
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

    [Fact]
    public void Channels_of_the_old_samples_get_their_own_frequencies_once()
    {
        var lab = new TestLab();
        lab.Add(1, 0, ("zones[0].channels[1].rxFrequencyMhz", "446.025"), ("zones[0].channels[1].txFrequencyMhz", "446.025"));
        var current = LabFile.Of(lab.Lab).ToJson();
        var old = JsonEditor.Change(current, "samplesVersion", null);

        Assert.Equal(446.025m, FrequencyOfGroupA(current));
        Assert.Equal(446.05m, FrequencyOfGroupA(old));

        static decimal FrequencyOfGroupA(string json) =>
            LabFile.Read(json).File!.Radios[0].Codeplug.Configuration.Zones[0].Channels[1].RxFrequencyMhz;
    }
}
