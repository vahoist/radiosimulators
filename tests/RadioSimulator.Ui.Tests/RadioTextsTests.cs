using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Ui.Radios;

namespace RadioSimulator.Ui.Tests;

public class RadioTextsTests
{
    private static readonly RadioConfiguration Configuration =
        ConfigurationReader.Read(SampleConfigurations.Read("student-1.json")).Configuration!;

    [Theory]
    [InlineData(RadioLanguage.En, "Zone 2, channel 1")]
    [InlineData(RadioLanguage.Ru, "Зона 2, канал 1")]
    [InlineData(RadioLanguage.Uk, "Зона 2, канал 1")]
    public void The_radio_says_the_zone_and_channel_in_its_own_language(RadioLanguage language, string expected)
    {
        var zone = Configuration.Zones[1];

        Assert.Equal(expected, new Announcement(zone, 1, zone.Channels[0]).Say(Configuration, language));
    }

    [Fact]
    public void An_unprogrammed_position_is_announced_as_such() =>
        Assert.Equal(
            "Zone 1, channel 9, not programmed",
            new Announcement(Configuration.Zones[0], 9, null).Say(Configuration, RadioLanguage.En));

    [Fact]
    public void Every_button_function_and_reason_has_its_own_words()
    {
        AssertDifferent(Enum.GetValues<ProgrammableButton>().Select(TestTexts.Localizer.Name));
        AssertDifferent(Enum.GetValues<ButtonFunction>().Select(TestTexts.Localizer.Name));
        AssertDifferent(Enum.GetValues<TransmitBlock>().Select(TestTexts.Localizer.Reason));
    }

    private static void AssertDifferent(IEnumerable<string> texts)
    {
        var all = texts.ToList();
        Assert.Equal(all.Distinct(), all);
    }
}
