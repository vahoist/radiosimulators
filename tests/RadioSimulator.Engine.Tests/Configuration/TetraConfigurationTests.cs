using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Tests.Configuration;

public class TetraConfigurationTests
{
    private const string Sample = "hytera-pt580h-plus.json";
    private const string DirectGroup = "zones[0].channels[0]";
    private const string NetworkGroup = "zones[1].channels[0]";

    [Fact]
    public void The_sample_has_a_folder_for_each_mode()
    {
        var configuration = ConfigurationReader.Read(SampleConfigurations.Read(Sample)).Configuration!;

        Assert.Equal((1, 1, "12345678", "Class"), (configuration.Tetra!.Mcc, configuration.Tetra.Mnc, configuration.Tetra.Puk, configuration.Tetra.EmergencyContact));
        Assert.Contains(new StatusMessage("Arrived", 2), configuration.Tetra.StatusMessages);
        Assert.Equal(new TetraSettings(TetraMode.Dmo, "Class"), configuration.Zones[0].Channels[0].Tetra);
        Assert.Equal(415.025m, configuration.Zones[0].Channels[0].TxFrequencyMhz);
        Assert.Equal(new TetraSettings(TetraMode.Tmo, "Class"), configuration.Zones[1].Channels[0].Tetra);
    }

    [Theory]
    [InlineData("tetra", null, ProblemKind.Missing)]
    [InlineData("tetra.mcc", "1000", ProblemKind.OutOfRange, 1, 999)]
    [InlineData("tetra.mnc", "16384", ProblemKind.OutOfRange, 0, 16383)]
    [InlineData("tetra.puk", "\"1234\"", ProblemKind.EightDigitsExpected)]
    [InlineData("tetra.puk", "\"1234567a\"", ProblemKind.EightDigitsExpected)]
    [InlineData("tetra.statusMessages[1].name", "\"On my way\"", ProblemKind.Duplicate, "On my way")]
    [InlineData("tetra.statusMessages[1].number", "1", ProblemKind.Duplicate, 1)]
    [InlineData("tetra.emergencyContact", "\"Nobody\"", ProblemKind.NotFound, "Nobody")]
    [InlineData(DirectGroup + ".frequencyMhz", null, ProblemKind.Missing)]
    [InlineData(NetworkGroup + ".frequencyMhz", "415", ProblemKind.DmoOnly)]
    [InlineData(NetworkGroup + ".rxFrequencyMhz", "415", ProblemKind.NotOnTetra)]
    [InlineData(NetworkGroup + ".colorCode", "1", ProblemKind.NotOnTetra)]
    [InlineData(NetworkGroup + ".squelch", "\"tight\"", ProblemKind.NotOnTetra)]
    [InlineData(NetworkGroup + ".contact", "\"Nobody\"", ProblemKind.NotFound, "Nobody")]
    [InlineData(NetworkGroup + ".contact", "\"Student 1\"", ProblemKind.GroupCallExpected, "Student 1")]
    public void A_mistake_is_found_at_its_place(string path, string? value, ProblemKind kind, params object[] details) =>
        AssertProblem(Sample, path, value, path, kind, details);

    [Fact]
    public void A_folder_has_one_mode() =>
        AssertProblem(
            Sample, "zones[0].channels[1]", """{ "name": "Mixed", "type": "tetra", "mode": "tmo", "contact": "Class" }""",
            "zones[0].channels[1].mode", ProblemKind.OneModePerFolder);

    [Fact]
    public void A_dmr_channel_has_no_mode() =>
        AssertProblem("student-1.json", DirectGroup + ".mode", "\"tmo\"", DirectGroup + ".mode", ProblemKind.TetraOnly);

    [Fact]
    public void A_dmr_radio_does_not_take_tetra_settings()
    {
        var problems = ModelChecker.Check(
            ConfigurationReader.Read(SampleConfigurations.Read(Sample)).Configuration!,
            RadioModels.All.Single(model => model.Name == "PD505"));

        Assert.Equal(6, problems.Count);
        Assert.All(problems, problem => Assert.Equal(ProblemKind.NotOnThisModel, problem.Kind));
    }

    private static void AssertProblem(
        string sample, string changedPath, string? value, string path, ProblemKind kind, params object[] details)
    {
        var json = JsonEditor.Change(SampleConfigurations.Read(sample), changedPath, value);

        var problem = Assert.Single(ConfigurationReader.Read(json).Problems);

        Assert.Equal((path, kind), (problem.Path, problem.Kind));
        Assert.Equal(details.Select(detail => detail.ToString()), problem.Details.Select(detail => detail.ToString()));
    }
}
