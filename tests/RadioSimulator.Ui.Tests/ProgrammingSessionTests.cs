using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Programming;
using RadioSimulator.Ui.Files;
using RadioSimulator.Ui.Labs;
using RadioSimulator.Ui.Programming;

namespace RadioSimulator.Ui.Tests;

public class ProgrammingSessionTests
{
    private readonly FakeTimeProvider _clock = new();
    private readonly BrowserStorage _browser = new();

    [Fact]
    public async Task Changes_reach_the_radio_only_when_they_are_written()
    {
        var (session, labs) = await StartAsync();
        var radio = labs.Lab.Radios[0];
        session.Read(radio);

        ChangeAlias(session, "New name");
        Assert.True(session.HasChanges);
        Assert.NotEqual("New name", radio.Radio.Configuration.General.RadioAlias);

        session.Write();
        Assert.False(session.HasChanges);
        Assert.Equal("New name", radio.Radio.Configuration.General.RadioAlias);
        Assert.False(ProgrammingSession.IsReachable(radio));
    }

    [Fact]
    public async Task Unwritten_changes_survive_a_reload()
    {
        var (session, labs) = await StartAsync();
        session.Read(labs.Lab.Radios[1]);
        ChangeAlias(session, "New name");
        session.Selected = "zones";
        await PassAsync(1);

        var (next, nextLabs) = await StartAsync();

        Assert.Equal(session.Editor!.ToJson(), next.Editor!.ToJson());
        Assert.True(next.HasChanges);
        Assert.Equal("zones", next.Selected);
        Assert.Same(nextLabs.Lab.Radios[1], next.Source);
    }

    [Fact]
    public async Task Unwritten_changes_find_their_radio_when_removed_devices_are_gone()
    {
        var (session, labs) = await StartAsync();
        session.Read(labs.Lab.Radios[1]);
        ChangeAlias(session, "New name");
        await PassAsync(1);
        // The first radio is a model that a newer version no longer has.
        var key = _browser.Texts.Single(text => text.Value.Contains("\"radios\"")).Key;
        var lab = JsonNode.Parse(_browser.Texts[key])!;
        lab["radios"]![0]!["model"] = "PD505";
        lab["radios"]![0]!["name"] = "First";
        _browser.Texts[key] = lab.ToJsonString();

        var (next, nextLabs) = await StartAsync();

        Assert.Equal(["First"], nextLabs.RemovedDevices);
        Assert.Equal(2, nextLabs.Lab.Devices.Count);
        Assert.Same(nextLabs.Lab.Radios[0], next.Source);

        nextLabs.ForgetRemoved();
        await PassAsync(1);
        Assert.DoesNotContain("PD505", _browser.Texts[key]);
        Assert.Empty((await StartAsync()).Labs.RemovedDevices);
    }

    [Theory]
    [InlineData("R7")]
    [InlineData("SLR 5500")]
    public async Task A_new_device_joins_the_lab_when_it_is_written(string start)
    {
        var modelName = ProgrammingSession.Models.First(name => name.StartsWith(start));
        var (session, _) = await StartAsync();
        session.CreateDevice(modelName);
        Assert.Empty(session.Problems);
        await PassAsync(1);

        var (next, labs) = await StartAsync();
        Assert.True(next.IsNewDevice && next.HasChanges);
        Assert.Equal(3, labs.Lab.Devices.Count);
        next.Write();

        Assert.Equal(4, labs.Lab.Devices.Count);
        Assert.Same(next.Source, labs.Selected);
        Assert.Equal(modelName, ProgrammingSession.ModelOf(next.Source!));
        Assert.False(next.IsNewDevice || next.HasChanges);
    }

    [Fact]
    public async Task A_device_off_the_map_can_be_programmed()
    {
        var (session, labs) = await StartAsync();
        var radio = labs.Lab.Radios[0];
        labs.Lab.SetOnMap(radio, false);
        session.Read(radio);
        ChangeAlias(session, "New name");

        Assert.True(ProgrammingSession.IsReachable(radio));
        session.Write();

        Assert.Equal("New name", radio.Radio.Configuration.General.RadioAlias);
        Assert.False(radio.IsOnMap);
    }

    [Fact]
    public async Task A_removed_device_is_no_longer_the_source()
    {
        var (session, labs) = await StartAsync();
        session.Read(labs.Lab.Radios[0]);

        labs.Lab.Remove(labs.Lab.Radios[0]);

        Assert.Null(session.Source);
        Assert.NotNull(session.Editor);
    }

    [Fact]
    public async Task Saved_settings_of_an_unknown_model_are_ignored()
    {
        _browser.Texts["programming"] = """{ "model": "Old", "settings": {} }""";

        var (session, _) = await StartAsync();

        Assert.Null(session.Editor);
    }

    [Fact]
    public async Task A_clone_gets_the_settings_and_its_own_identity()
    {
        var (session, labs) = await StartAsync();
        var target = (LabRadio)labs.AddDevice("DP4400e");
        session.CreateNew("DP4400e");

        Assert.Equal([labs.Lab.Radios[0], target], session.CloneTargets);
        Assert.NotEmpty(session.Clone(target, 0, "Copy"));
        Assert.Empty(session.Clone(target, 77, "Copy"));
        Assert.Equal((77, "Copy"), (target.Radio.Configuration.General.RadioId, target.Radio.Configuration.General.RadioAlias));
    }

    [Fact]
    public async Task Another_maker_brings_its_own_names_and_keeps_the_settings()
    {
        var (session, _) = await StartAsync();
        session.CreateNew("DP4400e");
        ChangeAlias(session, "New name");

        session.ChangeModel("HP785");

        Assert.Same(SettingsForm.HyteraRadio, session.Editor!.Form);
        Assert.Contains("New name", session.Editor.ToJson());
        Assert.Empty(session.Problems);
    }

    [Fact]
    public async Task A_file_opens_with_a_model_that_suits_it()
    {
        var (session, _) = await StartAsync();
        var json = SettingsForm.Repeater.EmptyJson;

        Assert.Empty(session.OpenFile("repeater.json", json));
        Assert.Equal("SLR 5500", session.ModelName);
        Assert.NotEmpty(session.OpenFile("broken.json", "{"));
        Assert.Equal("repeater.json", session.FileName);
    }

    private async Task<(ProgrammingSession Session, LabSession Labs)> StartAsync()
    {
        var files = new FileStore(_browser);
        var labs = new LabSession(_clock, files, TestTexts.Localizer, new(files, _clock));
        var session = new ProgrammingSession(labs, files, _clock);
        await session.LoadAsync();
        await PassAsync(3);
        return (session, labs);
    }

    private async Task PassAsync(int seconds)
    {
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        await Task.Yield();
    }

    private static void ChangeAlias(ProgrammingSession session, string alias)
    {
        var field = SettingsForm.Radio.SetOf("general").Fields.Single(field => field.Path == "radioAlias");
        session.Editor!.Set("general", field, JsonValue.Create(alias));
        session.Check();
    }
}
