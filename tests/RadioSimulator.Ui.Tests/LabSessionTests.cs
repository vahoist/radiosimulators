using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Ui.Files;
using RadioSimulator.Ui.Labs;

namespace RadioSimulator.Ui.Tests;

public class LabSessionTests
{
    private readonly FakeTimeProvider _clock = new();
    private readonly BrowserStorage _browser = new();

    [Fact]
    public async Task The_own_lab_comes_back_after_an_exercise_also_after_a_reload()
    {
        var (session, _) = await StartAsync();
        session.Lab.Remove(session.Lab.Devices[0]);
        var own = session.CurrentJson;

        session.Start(SampleExercises.Read("repeater"));
        await SaveAsync();
        (session, _) = await StartAsync();
        Assert.NotNull(session.Lab.Exercise);
        Assert.True(session.KeepsOwnLab);
        // A second exercise doesn't become the own lab.
        session.Start(SampleExercises.Read("color-code"));
        session.EndExercise();
        Assert.Equal(own, session.CurrentJson);
        await SaveAsync();
        (session, _) = await StartAsync();

        Assert.Equal(own, session.CurrentJson);
        Assert.False(session.KeepsOwnLab);
    }

    [Fact]
    public async Task An_exercise_starts_again_without_results()
    {
        var (session, _) = await StartAsync();
        var file = LabFile.Read(SampleExercises.Read("color-code").ToJson().Replace("d2458ab6", "d2458ab7", StringComparison.Ordinal)).File!;
        session.Start(file);
        session.Lab.ToggleStep(1);
        await SaveAsync();
        (session, _) = await StartAsync();
        Assert.Equal([1], session.Lab.Exercise!.StepsDone);

        session.StartAgain();

        Assert.False(session.Lab.Exercise!.HasResults);
        // The start of a result that a teacher opens isn't known.
        session.Lab.ToggleStep(1);
        session.Open(LabFile.Read(session.CurrentJson).File!);
        Assert.False(session.CanStartAgain);
    }

    [Fact]
    public async Task An_exercise_without_a_kept_lab_leaves_its_devices()
    {
        // Older versions didn't keep the own lab.
        _browser.Texts["lab"] = SampleExercises.Read("repeater").ToJson();
        var (session, _) = await StartAsync();

        session.EndExercise();

        Assert.Equal(3, session.Lab.Devices.Count);
        Assert.Null(session.Lab.Exercise);
    }

    [Fact]
    public async Task The_prepared_lab_goes_to_its_exercise()
    {
        var (session, library) = await StartAsync();
        var own = session.CurrentJson;
        var draft = ExerciseDraft.Create(session.NewLab());
        library.Add(draft);
        session.Prepare(draft);
        session.Lab.Remove(session.Lab.Devices[0]);
        await SaveAsync();
        (session, library) = await StartAsync();
        Assert.Equal(draft.Id, session.Prepared!.Id);

        // Starting an exercise also ends the preparation.
        session.Start(SampleExercises.Read("repeater"));
        session.EndExercise();
        await SaveAsync();
        (session, library) = await StartAsync();

        Assert.Equal(2, library.Find(draft.Id)!.Lab.Devices.Count);
        Assert.Equal(own, session.CurrentJson);
        Assert.Null(session.Prepared);
    }

    [Fact]
    public async Task Exercises_stay_in_the_browser_also_those_of_a_newer_version()
    {
        var (session, library) = await StartAsync();
        library.Add(ExerciseDraft.Create(session.NewLab()));
        await SaveAsync();
        var saved = JsonNode.Parse(_browser.Texts["exercises"])!.AsArray();
        saved.Add(new JsonObject { ["lab"] = new JsonObject { ["formatVersion"] = 9 } });
        _browser.Texts["exercises"] = saved.ToJsonString();

        (_, library) = await StartAsync();
        Assert.Single(library.Drafts);
        library.Remove(library.Drafts[0]);
        await SaveAsync();

        Assert.Contains("\"formatVersion\":9", _browser.Texts["exercises"]);
    }

    [Theory]
    [InlineData("Color: 1/2?", "Color- 1-2-.trbosim")]
    [InlineData("Вправа.", "Вправа.trbosim")]
    public void A_file_name_has_no_forbidden_signs(string title, string expected) =>
        Assert.Equal(expected, LabSession.FileNameOf(title));

    [Fact]
    public void The_ending_of_a_file_name_stays_after_a_long_title() =>
        Assert.EndsWith(" (editable).trbosim", LabSession.FileNameOf(new('a', 200), " (editable)"));

    private async Task<(LabSession, ExerciseLibrary)> StartAsync()
    {
        var files = new FileStore(_browser);
        var library = new ExerciseLibrary(files, _clock);
        var session = new LabSession(_clock, files, TestTexts.Localizer, library);
        await session.LoadAsync();
        return (session, library);
    }

    private async Task SaveAsync()
    {
        _clock.Advance(TimeSpan.FromSeconds(1));
        await Task.Yield();
    }
}
