using System.Text.Json.Nodes;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Labs;

public class ExerciseTests
{
    private readonly TestLab _lab = new();

    private Lab Lab => _lab.Lab;

    private IEnumerable<bool> Results => Lab.Exercise!.Checks.Select(check => check.IsMet);

    [Fact]
    public void A_private_call_completes_its_exercise()
    {
        Start("private-call");
        var caller = Device("caller");
        Call(caller);
        Assert.Equal([false, false], Results);

        AddContact(caller, """{ "name": "Partner", "callType": "private", "callId": 2 }""");
        Assert.Equal([true, false], Results);
        Program(caller, "zones[0].channels[0].contact", "\"Partner\"");
        Call(caller);

        Assert.Equal([true, true], Results);
        Assert.NotNull(Lab.Exercise!.CompletedAt);
        Assert.False(Device("other").LastResult!.Reception.IsHeard);
    }

    [Fact]
    public void The_right_color_code_completes_its_exercise()
    {
        Start("color-code");
        Call(Device("caller"));
        Assert.True(Device("right").LastResult!.Reception.IsHeard);
        Assert.False(Device("wrong").LastResult!.Reception.IsHeard);
        Assert.Equal([false, false], Results);

        Program(Device("wrong"), "zones[0].channels[0].colorCode", "1");
        Call(Device("caller"));

        Assert.NotNull(Lab.Exercise!.CompletedAt);
    }

    [Fact]
    public void Calls_through_the_repeater_complete_its_exercise()
    {
        Start("repeater");
        _lab.Clock.Advance(Repeater.StartUpTime);
        var (first, second) = (Device("first"), Device("second"));
        Call(first);
        Assert.Equal([false, false], Results);

        Program(first, "zones[0].channels[0].rxFrequencyMhz", "456.025");
        Program(second, "zones[0].channels[0].rxFrequencyMhz", "456.025");
        Call(first);
        Assert.Equal([true, false], Results);
        Assert.Null(Lab.Exercise!.CompletedAt);
        _lab.Clock.Advance(TimeSpan.FromSeconds(10));
        Call(second);

        Assert.NotNull(Lab.Exercise!.CompletedAt);
    }

    [Fact]
    public void The_result_is_in_the_file_of_the_student()
    {
        Start("color-code");
        Program(Device("wrong"), "zones[0].channels[0].colorCode", "1");
        Call(Device("caller"));
        var json = LabFile.Of(Lab).ToJson();

        var teacher = new TestLab();
        teacher.Lab.Open(LabFile.Read(json).File!);

        Assert.Equal(json, LabFile.Of(teacher.Lab).ToJson());
        Assert.Equal(Lab.Exercise!.CompletedAt, teacher.Lab.Exercise!.CompletedAt);
        Assert.All(teacher.Lab.Exercise.Checks, check => Assert.True(check.IsMet));
        Assert.Contains("Знайдіть", json);
    }

    [Fact]
    public void The_result_of_an_exercise_that_forbids_editing_still_forbids_it()
    {
        Lab.Open(LabFile.Read(JsonEditor.Change(FileOf("color-code"), "exercise.editingForbidden", "true")).File!);
        _lab.Clock.Advance(Radio.StartUpTime);
        Program(Device("wrong"), "zones[0].channels[0].colorCode", "1");
        Call(Device("caller"));

        var result = LabFile.Read(LabFile.Of(Lab).ToJson()).File!.Exercise!;

        Assert.True(result.IsEditingForbidden);
        Assert.NotNull(result.CompletedAt);
    }

    [Fact]
    public void A_setting_follows_the_radio_but_a_heard_call_and_the_completion_stay()
    {
        Start("color-code");
        Program(Device("wrong"), "zones[0].channels[0].colorCode", "1");
        Call(Device("caller"));
        var completedAt = Lab.Exercise!.CompletedAt;

        Program(Device("wrong"), "zones[0].channels[0].colorCode", "2");
        Assert.Equal([false, true], Results);
        Lab.Remove(Device("wrong"));

        Assert.Equal([false, true], Results);
        Assert.Equal(completedAt, Lab.Exercise.CompletedAt);
        // The student's file still opens, although a device of the checks is gone.
        Assert.NotNull(LabFile.Read(LabFile.Of(Lab).ToJson()).File!.Exercise);
    }

    [Fact]
    public void An_ended_exercise_leaves_its_devices()
    {
        Start("private-call");

        Lab.EndExercise();

        Assert.Null(Lab.Exercise);
        Assert.Equal(3, Lab.Devices.Count);
        Assert.DoesNotContain("exercise", LabFile.Of(Lab).ToJson());
    }

    [Fact]
    public void A_missing_value_counts_as_the_one_that_the_radio_uses()
    {
        var json = JsonEditor.Change(FileOf("color-code"), "exercise.checks[0].setting", """{ "device": "caller", "path": "zones[0].channels[0].power", "value": "high" }""");

        Lab.Open(LabFile.Read(json).File!);

        Assert.True(Results.First());
    }

    [Fact]
    public void Every_sample_exercise_has_all_languages_and_starts_unsolved()
    {
        foreach (var name in SampleExercises.Names)
        {
            var file = SampleExercises.Read(name);
            var exercise = file.Exercise!;
            var keys = file.Radios.Select(radio => radio.Key).Concat(file.Repeaters.Select(repeater => repeater.Key)).ToHashSet();

            Assert.True(Guid.TryParse(exercise.Id, out _));
            Assert.Equal(exercise.Id, SampleExercises.Find(exercise.Id)!.Exercise!.Id);
            Assert.All([exercise.Title, exercise.Task, .. exercise.Steps, .. exercise.Checks.Select(check => check.Text)],
                text => Assert.Equal(3, text.Texts.Count));
            Assert.All(exercise.Checks.SelectMany(check => check.Devices), key => Assert.Contains(key, keys));
            Assert.Null(exercise.CompletedAt);
            Assert.All(exercise.Checks, check => Assert.False(check.IsMet));
        }
    }

    [Fact]
    public void The_ticks_of_the_steps_are_in_the_file()
    {
        Start("color-code");
        Lab.ToggleStep(1);
        Lab.ToggleStep(3);
        Lab.ToggleStep(1);

        var exercise = LabFile.Read(LabFile.Of(Lab).ToJson()).File!.Exercise!;

        Assert.Equal([3], exercise.StepsDone);
        Assert.True(exercise.HasResults);
    }

    [Theory]
    [InlineData("\"color-code\"", "d2458ab6-0f7c-4b91-b3e8-58ca1f69e704")]
    [InlineData("\"D2458AB6-0F7C-4B91-B3E8-58CA1F69E704\"", "d2458ab6-0f7c-4b91-b3e8-58ca1f69e704")]
    [InlineData("\"my exercise\"", "my exercise")]
    public void Older_ids_still_open(string id, string expected) =>
        Assert.Equal(expected, LabFile.Read(JsonEditor.Change(FileOf("color-code"), "exercise.id", id)).File!.Exercise!.Id);

    [Theory]
    [InlineData("exercise.stepsDone", "[4]", "exercise.stepsDone", ProblemKind.OutOfRange)]
    [InlineData("exercise.checks", "[]", "exercise.checks", ProblemKind.Missing)]
    [InlineData("exercise.title", "{}", "exercise.title.en", ProblemKind.Missing)]
    [InlineData("exercise.checks[0].setting.path", "\"zones[0].colour\"", "exercise.checks[0].setting.path", ProblemKind.NotFound)]
    [InlineData("exercise.checks[1].call.callType", "\"secret\"", "exercise.checks[1].call.callType", ProblemKind.NotAllowed)]
    [InlineData("exercise.checks[1].passedAt", "\"today\"", "exercise.checks[1].passedAt", ProblemKind.NotAllowed)]
    [InlineData("radios[1].key", "\"caller\"", "radios[1].key", ProblemKind.Duplicate)]
    public void A_wrong_exercise_is_rejected_with_its_problem(string path, string value, string problemPath, ProblemKind kind)
    {
        var (file, problems) = LabFile.Read(JsonEditor.Change(FileOf("color-code"), path, value));

        Assert.Null(file);
        Assert.Equal((problemPath, kind), (problems[0].Path, problems[0].Kind));
    }

    [Fact]
    public void A_text_in_one_language_is_shown_in_every_language()
    {
        var json = JsonEditor.Change(FileOf("color-code"), "exercise.title", """{ "uk": "Завдання" }""");

        Assert.Equal("Завдання", LabFile.Read(json).File!.Exercise!.Title.In("ru"));
    }

    private static string FileOf(string id)
    {
        var lab = new TestLab();
        lab.Lab.Open(SampleExercises.Read(id));
        return LabFile.Of(lab.Lab).ToJson();
    }

    private void Start(string id)
    {
        Lab.Open(SampleExercises.Read(id));
        _lab.Clock.Advance(Radio.StartUpTime);
    }

    private LabRadio Device(string key) => Lab.Radios.Single(radio => radio.Key == key);

    /// <summary>The first press can only wake a repeater up.</summary>
    private void Call(LabRadio radio)
    {
        radio.Talk();
        _lab.Clock.Advance(Radio.RepeaterWakeTime);
        radio.StopTalking();
        _lab.Clock.Advance(TimeSpan.FromSeconds(1));
    }

    private void Program(LabRadio radio, string path, string value) => Write(radio, JsonEditor.Change(radio.Codeplug.Json, path, value));

    private void AddContact(LabRadio radio, string contact)
    {
        var configuration = JsonNode.Parse(radio.Codeplug.Json)!;
        configuration["contacts"]!.AsArray().Add(JsonNode.Parse(contact));
        Write(radio, configuration.ToJsonString());
    }

    private void Write(LabRadio radio, string json)
    {
        var (codeplug, problems) = Codeplug.Read(json, radio.Radio.Model);
        Assert.Empty(problems);
        Lab.Program(radio, codeplug!);
        _lab.Clock.Advance(Radio.StartUpTime);
    }
}
