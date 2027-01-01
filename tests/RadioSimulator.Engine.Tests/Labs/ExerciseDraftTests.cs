using System.Text.Json.Nodes;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;

namespace RadioSimulator.Engine.Tests.Labs;

public class ExerciseDraftTests
{
    [Fact]
    public void A_new_exercise_has_a_guid_and_says_what_is_missing()
    {
        var draft = ExerciseDraft.Create(OwnLab());

        Assert.True(Guid.TryParse(draft.Id, out _));
        Assert.Equal([DraftProblemKind.NoTitle, DraftProblemKind.NoTask, DraftProblemKind.NoChecks], draft.Problems.Select(problem => problem.Kind));
        Assert.Null(draft.ToFile());
        Assert.All(draft.Lab.Devices, device => Assert.NotEmpty(device.Key));
    }

    [Fact]
    public void Every_ready_exercise_survives_the_editor_unchanged()
    {
        foreach (var name in SampleExercises.Names)
        {
            var file = SampleExercises.Read(name);
            var draft = ExerciseDraft.From(file, keepsId: true);

            var kept = ExerciseDraft.Read(JsonNode.Parse(draft.ToJson().ToJsonString()))!;

            Assert.Equal(file.ToJson(), kept.ToFile()!.ToJson());
            Assert.All(kept.Checks, check => Assert.False(check.IsHandWritten));
            Assert.All(kept.Checks, check => Assert.False(check.IsMetAtStart(kept.Lab)));
        }
    }

    [Fact]
    public void Only_a_copy_gets_a_new_guid()
    {
        var file = SampleExercises.Read("repeater");
        var draft = ExerciseDraft.From(file, keepsId: true);
        var copy = draft.Copy("{0} (copy)");

        Assert.Equal(file.Exercise!.Id, draft.Id);
        Assert.NotEqual(draft.Id, copy.Id);
        Assert.NotEqual(draft.Id, ExerciseDraft.From(file, keepsId: false).Id);
        Assert.EndsWith(" (copy)", copy.Title["uk"]);
        Assert.True(Guid.TryParse(ExerciseDraft.From(LabFile.Read(JsonEditor.Change(file.ToJson(), "exercise.id", "\"mine\"")).File!, keepsId: true).Id, out _));
    }

    [Fact]
    public void An_exercise_that_forbids_editing_has_a_file_for_students_and_one_for_its_author()
    {
        var draft = ExerciseDraft.From(SampleExercises.Read("repeater"), keepsId: true);
        draft.ForbidsEditing = true;

        var student = ExerciseDraft.From(LabFile.Read(draft.ToFile()!.ToJson()).File!, keepsId: true);
        var author = ExerciseDraft.From(LabFile.Read(draft.ToEditableFile()!.ToJson()).File!, keepsId: true);

        Assert.False(draft.IsReadOnly);
        Assert.Equal((true, draft.Id), (student.IsReadOnly, student.Id));
        Assert.Equal((false, draft.Id), (author.IsReadOnly, author.Id));
        Assert.Null(student.ToEditableFile());
        // The browser keeps it, and neither a saved file nor a copy takes the ban away.
        var kept = ExerciseDraft.Read(JsonNode.Parse(student.ToJson().ToJsonString()))!;
        Assert.True(kept.IsReadOnly);
        Assert.Equal(draft.ToFile()!.ToJson(), kept.ToFile()!.ToJson());
        Assert.True(kept.Copy("{0}").IsReadOnly);
    }

    [Fact]
    public void An_incomplete_exercise_is_kept_as_it_is()
    {
        var draft = ExerciseDraft.Create(OwnLab());
        draft.Title["uk"] = "Вправа ";
        draft.Steps.Add(new());
        draft.Checks.Add(new() { IsCall = true, From = "radio-1", Type = CallType.Private });

        var kept = ExerciseDraft.Read(JsonNode.Parse(draft.ToJson().ToJsonString()))!;

        Assert.Equal((draft.Id, "Вправа ", 1), (kept.Id, kept.Title["uk"], kept.Steps.Count));
        Assert.Equal((true, "radio-1", "", CallType.Private), (kept.Checks[0].IsCall, kept.Checks[0].From, kept.Checks[0].To, kept.Checks[0].Type));
        Assert.Contains(new(DraftProblemKind.NoDevice, 1), kept.Problems);
        Assert.Null(ExerciseDraft.Read(JsonNode.Parse("""{ "id": "x" }""")));
    }

    [Fact]
    public void A_finished_exercise_opens_as_a_lab_file()
    {
        var draft = ExerciseDraft.Create(OwnLab());
        draft.Title["en"] = "Title";
        draft.Task["en"] = "Task";
        draft.Steps.Add(new());
        var check = new DraftCheck();
        check.Look("radio-1", "buttons");
        check.Fields.Add(new("side1.shortPress", "monitor"));
        check.Fields.Add(new("side1.longPress", "scan"));
        check.Fields.Add(new("longPressMs", 1500));
        check.Text["en"] = "The side button";
        draft.Checks.Add(check);

        var file = LabFile.Read(draft.ToFile()!.ToJson()).File!;

        Assert.Equal(draft.Id, file.Exercise!.Id);
        // An empty step isn't one.
        Assert.Empty(file.Exercise.Steps);
        Assert.Equal(3, ExerciseDraft.From(file, keepsId: true).Checks[0].Fields.Count);
    }

    [Fact]
    public void A_check_that_the_start_already_meets_is_found()
    {
        var draft = ExerciseDraft.Create(OwnLab());
        var check = new DraftCheck();
        check.Look("radio-1", "zones[0].channels[0]");
        // The file doesn't have the power, so the radio uses the default.
        check.Fields.Add(new("power", "high"));
        check.Fields.Add(new("colorCode", 1));
        Assert.True(check.IsMetAtStart(draft.Lab));

        check.Fields[1] = new("colorCode", 2);

        Assert.False(check.IsMetAtStart(draft.Lab));
    }

    [Theory]
    [InlineData("abc", true)]
    [InlineData("99", true)]
    [InlineData("15", false)]
    public void A_wrong_number_is_reported(string value, bool isWrong)
    {
        var draft = ExerciseDraft.Create(OwnLab());
        var check = new DraftCheck();
        check.Look("radio-1", "zones[0].channels[0]");
        check.Fields.Add(new("colorCode", decimal.TryParse(value, out var number) ? JsonValue.Create(number) : JsonValue.Create(value)));
        draft.Checks.Add(check);

        Assert.Equal(isWrong, draft.Problems.Any(problem => problem.Kind == DraftProblemKind.WrongValue));
    }

    [Theory]
    [InlineData("general", "groupCallHangTimeMs", "1250", true)]
    [InlineData("general", "groupCallHangTimeMs", "1500", false)]
    [InlineData("general", "password", "\"12\"", true)]
    [InlineData("general", "radioAlias", "\"A name that is too long\"", true)]
    [InlineData("zones[0].channels[0]", "rxFrequencyMhz", "200", true)]
    [InlineData("zones[0].channels[0]", "rxFrequencyMhz", "150", false)]
    [InlineData("zones[].channels[]", "contact", "\"Not there yet\"", false)]
    public void A_value_that_the_device_can_never_have_is_reported(string item, string field, string value, bool isWrong)
    {
        var draft = ExerciseDraft.Create(OwnLab());
        var check = new DraftCheck();
        check.Look("radio-1", item);
        check.Fields.Add(new(field, JsonNode.Parse(value)));
        draft.Checks.Add(check);

        Assert.Equal(isWrong, draft.Problems.Any(problem => problem.Kind == DraftProblemKind.WrongValue));
        Assert.Equal(isWrong, check.FindWrongValues(draft.Lab.Devices[0])[field].Any());
    }

    [Fact]
    public void A_new_start_lab_keeps_the_checks_of_devices_with_the_same_name()
    {
        var draft = ExerciseDraft.From(SampleExercises.Read("private-call"), keepsId: true);
        var keys = draft.Lab.Devices.ToDictionary(device => device.Name, device => device.Key);

        draft.Lab = OwnLab();

        Assert.Equal(keys["Student 1"], draft.Lab.Devices.First(device => device.Name == "Student 1").Key);
    }

    private static LabFile OwnLab()
    {
        var lab = new TestLab().Lab;
        lab.AddNewRadio(RadioModels.All.First(model => model.Name == "DP4800e"));
        lab.AddNewRadio(RadioModels.All.First(model => model.Name == "R7"));
        lab.AddNewRepeater("Repeater {0}");
        return LabFile.Of(lab);
    }
}
