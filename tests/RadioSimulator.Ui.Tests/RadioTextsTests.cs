using Microsoft.Extensions.Time.Testing;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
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

    [Fact]
    public void The_display_has_words_for_everything_in_every_language()
    {
        var labels = new[]
        {
            typeof(MenuItem), typeof(MenuOption), typeof(PowerLevel), typeof(Squelch),
            typeof(CallType), typeof(BatteryLevel), typeof(RadioLanguage), typeof(ScreenWord), typeof(CallDirection), typeof(NotificationKind),
        }.SelectMany(type => Enum.GetValues(type).Cast<object>()).ToList();

        foreach (var language in Enum.GetValues<RadioLanguage>())
        {
            Assert.All(labels, label => Assert.NotEmpty(RadioTexts.Name(label, language)));
            AssertDifferent(Enum.GetValues<MenuItem>().Select(item => RadioTexts.Name(item, language)));
            AssertDifferent(Enum.GetValues<NoticeKind>().Select(kind => RadioTexts.Message(new(kind, "A"), language)));
        }
    }

    [Theory]
    [InlineData(CallType.Group, 2, 101, "Student 2", "Group A")]
    [InlineData(CallType.Private, 7, null, "7", "")]
    [InlineData(CallType.All, 2, null, "Student 2", "All Call")]
    public void The_display_shows_the_caller_and_the_group(CallType type, int caller, int? group, string main, string bottom)
    {
        var configuration = ConfigurationReader.Read(SampleConfigurations.Read("student-3.json")).Configuration!;
        var clock = new FakeTimeProvider();
        var radio = new Radio(RadioModels.All.Single(model => model.Name == "DP4800e"), configuration, clock);
        radio.TurnVolumeKnob(5);
        clock.Advance(Radio.StartUpTime);
        Assert.Equal(new ScreenText("Class", "Direct"), radio.ScreenText());

        radio.StartReceiving(new(type, caller, GroupId: group));

        Assert.Equal(new ScreenText(main, Bottom: bottom), radio.ScreenText());
    }

    private static void AssertDifferent(IEnumerable<string> texts)
    {
        var all = texts.ToList();
        Assert.Equal(all.Distinct(), all);
    }
}
