using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Repeaters;

/// <summary>The allowed values. The sections are from the CPS help, MN006055A01-AB.</summary>
public class RepeaterCodeplugTests
{
    [Fact]
    public void The_sample_is_the_mirror_image_of_the_sample_radios()
    {
        var channel = ConfigurationReader.Read(SampleConfigurations.Read("student-1.json")).Configuration!.Zones[1].Channels[0];
        var repeater = RepeaterCodeplug.Sample.Configuration;

        Assert.Equal((channel.TxFrequencyMhz, channel.RxFrequencyMhz), (repeater.RxFrequencyMhz, repeater.TxFrequencyMhz));
        Assert.Equal(channel.Digital!.ColorCode, repeater.ColorCode);
    }

    [Theory]
    [Trait("Section", "2.4.1.1, 2.4.1.18–20 and 2.46.1.8")]
    [InlineData("general.inactivityTimerMs", "500", ProblemKind.OutOfRange)]
    [InlineData("general.inactivityTimerMs", "1250", ProblemKind.NotInSteps)]
    [InlineData("general.groupCallHangTimeMs", "6500", ProblemKind.LongerThanInactivityTimer)]
    [InlineData("general.privateCallHangTimeMs", "7000", ProblemKind.LongerThanInactivityTimer)]
    [InlineData("general.emergencyCallHangTimeMs", "7500", ProblemKind.OutOfRange)]
    [InlineData("channel.colorCode", "16", ProblemKind.OutOfRange)]
    [InlineData("channel.txFrequencyMhz", "160", ProblemKind.SeveralBands)]
    [InlineData("channel.txFrequencyMhz", "200", ProblemKind.OutOfBand)]
    [InlineData("channel.txFrequencyMhz", "600", ProblemKind.OutOfBand)]
    [InlineData("security.rasKey", "\"000000\"", ProblemKind.RasOnly)]
    [InlineData("channel.power", "\"medium\"", ProblemKind.NotAllowed)]
    public void A_wrong_value_gives_one_problem_at_its_place(string path, string value, ProblemKind kind)
    {
        var json = JsonEditor.Change(RepeaterCodeplug.Sample.Json, path, value);

        var problem = Assert.Single(RepeaterCodeplug.Read(json, RepeaterModel.Slr5500).Problems);

        Assert.Equal((path, kind), (problem.Path, problem.Kind));
    }

    [Theory]
    [Trait("Section", "2.10.5.7–13")]
    [InlineData("""{ "authentication": "enabled" }""", "security.rasKey", ProblemKind.Missing)]
    [InlineData("""{ "authentication": "enabled", "rasKey": "short" }""", "security.rasKey", ProblemKind.RasKeyExpected)]
    [InlineData("""{ "authentication": "migration", "rasKey": "with space" }""", "security.rasKey", ProblemKind.RasKeyExpected)]
    [InlineData("""{ "authentication": "enabled", "rasKey": "000000", "radioIdRanges": [{ "name": "A", "min": 9, "max": 3 }] }""", "security.radioIdRanges[0].max", ProblemKind.OutOfRange)]
    public void Ras_needs_a_correct_key_and_ranges(string security, string path, ProblemKind kind)
    {
        var json = JsonEditor.Change(RepeaterCodeplug.Sample.Json, "security", security);

        var problem = Assert.Single(RepeaterCodeplug.Read(json, RepeaterModel.Slr5500).Problems);

        Assert.Equal((path, kind), (problem.Path, problem.Kind));
    }

    /// <summary>The bands 403–470 and 450–527 MHz overlap. The first one must not hide the second.</summary>
    [Theory]
    [InlineData("460.025", "470.025", null)]
    [InlineData("446.025", "470.025", "403–470")]
    [InlineData("465.025", "527.1", "136–174, 300–360, 350–400, 403–470, 450–527")]
    public void Overlapping_bands_allow_what_one_of_them_has(string rx, string tx, string? ranges)
    {
        var json = JsonEditor.Change(JsonEditor.Change(RepeaterCodeplug.Sample.Json, "channel.rxFrequencyMhz", rx), "channel.txFrequencyMhz", tx);

        var problem = RepeaterCodeplug.Read(json, RepeaterModel.Slr5500).Problems.SingleOrDefault();

        Assert.Equal(ranges, problem?.Details.Single());
    }
}
