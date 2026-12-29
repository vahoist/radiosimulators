using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Tests.Models;

public class RadioModelTests
{
    private const string Dp4400e = "dp4400e.json";

    public static TheoryData<string> FileNames => new(RadioModels.FileNames);

    [Theory]
    [MemberData(nameof(FileNames))]
    public void Every_model_file_loads(string fileName) =>
        Assert.Empty(RadioModelReader.Read(RadioModels.Read(fileName)).Problems);

    [Fact]
    public void The_dp4400e_has_no_display_and_no_menu()
    {
        var model = Load();

        Assert.Equal("DP4400e", model.Name);
        Assert.Null(model.Display);
        Assert.Empty(model.Menu);
        Assert.False(model.Has(ControlKind.Keypad));
        Assert.True(model.Has(ControlKind.Side3));
    }

    [Fact]
    public void The_pd505_follows_its_manual()
    {
        var model = RadioModels.All.Single(model => model.Name == "PD505");

        Assert.Equal(Maker.Hytera, model.Maker);
        Assert.Null(model.Display);
        Assert.Null(model.PasswordEntry);
        Assert.Equal(
            [ControlKind.VolumeKnob, ControlKind.ChannelKnob, ControlKind.Ptt, ControlKind.Side1], model.Controls.Select(control => control.Kind));
        Assert.Equal((256, 16, 16), (model.Limits.Channels.Count, model.Limits.Zones.Count, model.Limits.ChannelsPerZone.Count));
    }

    [Fact]
    public void Hytera_rules_come_only_from_hytera_documents() =>
        Assert.All(RadioModels.All.Where(model => model.Maker == Maker.Hytera).SelectMany(model => model.Manuals), manual =>
            Assert.StartsWith("Hytera", manual.Title));

    [Fact]
    public void Only_mobile_radios_have_no_charger() =>
        Assert.Equal(["DM4600e", "HM785"], RadioModels.All.Where(model => model.Charger.Count == 0).Select(model => model.Name));

    [Fact]
    public void The_r7_follows_its_guide()
    {
        var model = RadioModels.All.Single(model => model.Name == "R7");

        Assert.Equal((240, 320), (model.Display!.WidthPixels, model.Display.HeightPixels));
        Assert.Equal((1000, 250, 160), (model.Limits.Channels.Count, model.Limits.Zones.Count, model.Limits.ChannelsPerZone.Count));
        Assert.Equal("3-Dot", model.Controls.Single(control => control.Kind == ControlKind.Side1).Label);
        Assert.True(model.Has(Shortcut.IconNumbers) && model.Has(Shortcut.DirectChannelDial));
    }

    [Fact]
    public void The_r7a_has_only_buttons_and_knobs()
    {
        var model = RadioModels.All.Single(model => model.Name == "R7a");

        Assert.Null(model.Display);
        Assert.Empty(model.Menu);
        Assert.Equal((64, 4, 16), (model.Limits.Channels.Count, model.Limits.Zones.Count, model.Limits.ChannelsPerZone.Count));
        Assert.Equal(PasswordMethod.KnobAndSideButtons, model.PasswordEntry!.Method);
    }

    [Theory]
    [InlineData("controls[0].source", null, "controls[0].source.manual", ProblemKind.Missing)]
    [InlineData("led[3].source", """{ "manual": "userGuide" }""", "led[3].source.section", ProblemKind.Missing)]
    [InlineData("led[3].source.manual", "\"rumour\"", "led[3].source.manual", ProblemKind.NotFound)]
    [InlineData("limits.zones.source.manual", "\"rumour\"", "limits.zones.source.manual", ProblemKind.NotFound)]
    [InlineData("led[1].state", "\"poweringUp\"", "led[1].state", ProblemKind.Duplicate)]
    [InlineData("led[1].color", "\"blue\"", "led[1].color", ProblemKind.NotAllowed)]
    [InlineData("charger[1].source.manual", "\"rumour\"", "charger[1].source.manual", ProblemKind.NotFound)]
    [InlineData("charger[1].state", "\"poweringUp\"", "charger[1].state", ProblemKind.Duplicate)]
    [InlineData("led", null, "led", ProblemKind.Missing)]
    [InlineData("maker", null, "maker", ProblemKind.Missing)]
    [InlineData("powerKey", """{ "control": "p2", "source": { "manual": "rumour", "section": "1" } }""", "powerKey.source.manual", ProblemKind.NotFound)]
    [InlineData("menu", """[{ "item": "zone", "items": [{ "item": "contacts", "source": { "manual": "x", "section": "1" } }], "source": { "manual": "userGuide", "section": "1" } }]""",
        "menu[0].items[0].source.manual", ProblemKind.NotFound)]
    public void A_wrong_rule_is_reported_at_its_place(string path, string? value, string problemPath, ProblemKind kind)
    {
        var result = RadioModelReader.Read(JsonEditor.Change(RadioModels.Read(Dp4400e), path, value));

        Assert.Null(result.Model);
        Assert.Contains(result.Problems, problem => problem.Path == problemPath && problem.Kind == kind);
    }

    [Theory]
    [InlineData("DP4400e", "student-1.json", "student-2.json")]
    [InlineData("DP4800e", "student-3.json")]
    [InlineData("R7", "student-3.json")]
    [InlineData("DM4600e", "student-4-mobile.json")]
    [InlineData("R7a", "student-1.json", "student-2.json")]
    [InlineData("PD505", "hytera-pd505.json")]
    [InlineData("PT580H Plus", "hytera-pt580h-plus.json")]
    [InlineData("HP785", "hytera-hp785.json")]
    [InlineData("HM785", "hytera-hm785.json")]
    public void Every_model_has_samples_that_suit_it(string model, params string[] samples) =>
        Assert.Equal(samples, SampleConfigurations.Names.Where(name => ModelChecker.Check(
            Configuration(SampleConfigurations.Read(name)), RadioModels.All.Single(item => item.Name == model)).Count == 0));

    [Fact]
    public void The_dp4800e_has_a_display_a_keypad_and_a_menu()
    {
        var model = RadioModelReader.Read(RadioModels.Read("dp4800e.json")).Model!;

        Assert.Equal((132, 90), (model.Display!.WidthPixels, model.Display.HeightPixels));
        Assert.True(model.Has(ControlKind.Keypad));
        Assert.Equal(PasswordMethod.Keypad, model.PasswordEntry!.Method);
        Assert.Equal((1000, 250, 160), (model.Limits.Channels.Count, model.Limits.Zones.Count, model.Limits.ChannelsPerZone.Count));
        Assert.Equal([MenuItem.Zone, MenuItem.Contacts, MenuItem.Scan, MenuItem.Utilities], model.Menu.Select(entry => entry.Item));
    }

    [Theory]
    [InlineData("buttons.p1", """{ "shortPress": "scan" }""", "buttons.p1", ProblemKind.NotOnThisModel)]
    [InlineData("general.password", "\"5124\"", "general.password", ProblemKind.SideButtonDigitsExpected)]
    [InlineData("zones[0].channels[4].txFrequencyMhz", "150", "zones[0].channels[4].txFrequencyMhz", ProblemKind.OutOfBand)]
    public void Settings_that_the_model_lacks_are_reported(string path, string value, string problemPath, ProblemKind kind)
    {
        var problem = Assert.Single(Check(JsonEditor.Change(SampleConfigurations.Read("student-1.json"), path, value)));

        Assert.Equal((problemPath, kind), (problem.Path, problem.Kind));
    }

    [Fact]
    public void A_model_without_a_password_refuses_one()
    {
        var configuration = Configuration(JsonEditor.Change(SampleConfigurations.Read("student-1.json"), "general.password", "\"0123\""));

        Assert.Equal(
            new ConfigurationProblem("general.password", ProblemKind.NotOnThisModel),
            Assert.Single(ModelChecker.Check(configuration, Load() with { PasswordEntry = null })));
    }

    [Fact]
    public void The_power_key_has_no_function_for_a_long_press()
    {
        var configuration = Configuration(SampleConfigurations.Read("student-1.json"));
        var model = Load() with { PowerKey = new(ControlKind.Side1, KeyPress.LongPress, KeyPress.LongPress, Load().Controls[0].Source) };

        Assert.Equal(
            new ConfigurationProblem("buttons.side1.longPress", ProblemKind.NotOnThisModel),
            Assert.Single(ModelChecker.Check(configuration, model)));
    }

    [Fact]
    public void A_password_that_side_buttons_can_enter_is_accepted() =>
        Assert.Empty(Check(JsonEditor.Change(SampleConfigurations.Read("student-1.json"), "general.password", "\"0123\"")));

    [Fact]
    public void Too_many_zones_and_channels_are_reported()
    {
        var configuration = Configuration(SampleConfigurations.Read("student-1.json"));
        var zone = configuration.Zones[0] with { Channels = Enumerable.Repeat(configuration.Zones[0].Channels[0], 33).ToList() };

        var problems = ModelChecker.Check(configuration with { Zones = [zone, zone, zone] }, Load());

        Assert.Equal(
            [
                new("zones", ProblemKind.TooMany, 2),
                new("zones[].channels", ProblemKind.TooMany, 64),
                new("zones[0].channels", ProblemKind.TooMany, 16),
                new("zones[1].channels", ProblemKind.TooMany, 16),
                new("zones[2].channels", ProblemKind.TooMany, 16),
            ],
            problems);
    }

    private static IReadOnlyList<ConfigurationProblem> Check(string json) => ModelChecker.Check(Configuration(json), Load());

    private static RadioConfiguration Configuration(string json) => ConfigurationReader.Read(json).Configuration!;

    private static RadioModel Load() => RadioModelReader.Read(RadioModels.Read(Dp4400e)).Model!;
}
