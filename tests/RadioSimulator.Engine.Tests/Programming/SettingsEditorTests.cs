using System.Text.Json;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Programming;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Programming;

public class SettingsEditorTests
{
    private const string First = "zones[0].channels[0]";
    private const string Analogue = "zones[0].channels[4]";

    private readonly SettingsEditor _editor = Open("student-1.json");

    [Fact]
    public void An_unchanged_text_keeps_its_meaning() =>
        AssertSame(SampleConfigurations.Read("student-1.json"), _editor.ToJson());

    [Fact]
    public void The_empty_configurations_are_correct()
    {
        Assert.All(RadioModels.All, model => Assert.Empty(Codeplug.Read(SettingsForm.Of(model).EmptyJson, model).Problems));
        Assert.Empty(RepeaterCodeplug.Read(SettingsForm.Repeater.EmptyJson, RepeaterModel.Slr5500).Problems);
    }

    /// <summary>The form says what a missing value means, and the reader decides it. They must agree.</summary>
    [Theory]
    [InlineData("student-1.json")]
    [InlineData("student-3.json")]
    public void Writing_every_default_changes_nothing(string sample)
    {
        var editor = Open(sample);
        foreach (var set in editor.Form.Sets)
        {
            foreach (var item in editor.ItemsOf(set))
            {
                foreach (var field in set.Fields.Where(field => field.Default is not null && editor.IsVisible(item, field)))
                {
                    editor.Set(item, field, editor.ValueOf(item, field)!.DeepClone());
                }
            }
        }

        AssertSame(SampleConfigurations.Read(sample), editor.ToJson());
    }

    /// <summary>A new item is correct, and so is every choice and limit of the form.</summary>
    [Fact]
    public void Every_choice_and_limit_of_the_form_is_allowed()
    {
        foreach (var (form, json, read) in new (SettingsForm, string, Func<string, IReadOnlyList<ConfigurationProblem>>)[]
        {
            (SettingsForm.Radio, SampleConfigurations.Read("student-1.json"), text => ConfigurationReader.Read(text).Problems),
            (SettingsForm.HyteraRadio, SampleConfigurations.Read("hytera-hp785.json"), text => ConfigurationReader.Read(text).Problems),
            (SettingsForm.Repeater, SettingsForm.Repeater.EmptyJson, text => RepeaterCodeplug.Read(text, RepeaterModel.Slr5500).Problems),
        })
        {
            foreach (var set in form.Sets)
            {
                foreach (var field in set.Fields)
                {
                    var item = new SettingsEditor(form, json).ItemsOf(set).FirstOrDefault(item => new SettingsEditor(form, json).IsVisible(item, field));
                    var values = field.Choices.Select(choice => choice.Value.ToString()).Concat(
                        new[] { field.Min, field.Max }.OfType<decimal>().Select(number => number.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    foreach (var value in item is null || field.Kind == SettingsKind.Flags ? [] : values)
                    {
                        var editor = new SettingsEditor(form, json);
                        if (field.Choices.FirstOrDefault(choice => choice.Value.ToString() == value) is { } choice)
                        {
                            editor.Set(item!, field, choice.Value.DeepClone());
                        }
                        else
                        {
                            editor.SetText(item!, field, value);
                        }
                        Assert.DoesNotContain(read(editor.ToJson()), problem => problem.Path.EndsWith(field.Path, StringComparison.Ordinal)
                            && problem.Kind is ProblemKind.NotAllowed or ProblemKind.OutOfRange or ProblemKind.NotInSteps or ProblemKind.UnknownField or ProblemKind.TextExpected);
                    }
                }
            }
        }
    }

    [Fact]
    public void Added_items_are_correct_and_have_free_names()
    {
        foreach (var list in new[] { "contacts", "rxGroupLists", "scanLists", "zones[1].channels" })
        {
            Assert.NotEqual(_editor.NameOf(_editor.Add(list)), _editor.NameOf(_editor.Add(list)));
        }

        Assert.Empty(ConfigurationReader.Read(_editor.ToJson()).Problems);
    }

    [Fact]
    public void An_analogue_channel_loses_its_digital_values_and_gets_them_back_as_new()
    {
        Set(First, "type", "analog");
        Assert.Empty(ConfigurationReader.Read(_editor.ToJson()).Problems);
        Assert.False(_editor.IsVisible(First, Field(First, "colorCode")));

        Set(First, "type", "digital");
        Assert.Empty(ConfigurationReader.Read(_editor.ToJson()).Problems);
        Assert.Equal("1", _editor.TextOf(First, Field(First, "colorCode")));
        Assert.Equal("", _editor.TextOf(First, Field(First, "contact")));
    }

    [Fact]
    public void A_choice_that_disappears_goes_back_to_the_default()
    {
        Set(First, "admitCriteria", "colorCodeFree");

        Set(First, "type", "analog");

        Assert.Equal("always", _editor.TextOf(First, Field(First, "admitCriteria")));
        Assert.DoesNotContain(_editor.ChoicesOf(First, Field(First, "admitCriteria")), choice => choice.Label == "Color Code Free");
    }

    [Fact]
    public void Without_a_privacy_type_the_channels_lose_their_privacy()
    {
        Set("privacy", "type", "enhanced");
        var key = _editor.Add("privacy.keys");
        Set(First, "privacy", true);
        Set(First, "privacyKey", _editor.NameOf(key));
        Assert.Empty(ConfigurationReader.Read(_editor.ToJson()).Problems);

        Set("privacy", "type", "none");

        AssertSame(SampleConfigurations.Read("student-1.json"), _editor.ToJson());
    }

    [Fact]
    public void References_follow_a_new_name()
    {
        Set("contacts[0]", "name", "Team");
        Set("rxGroupLists[0]", "name", "Teams");
        Set("scanLists[0]", "name", "My scan");
        Set("zones[0]", "name", "Near");
        Set(First, "name", "Team channel");

        var (configuration, problems) = ConfigurationReader.Read(_editor.ToJson());
        Assert.Empty(problems);
        var channel = configuration!.Zones[0].Channels[0];
        Assert.Equal(("Team", "Teams", "My scan"), (channel.Digital!.Contact, channel.Digital.RxGroupList, channel.ScanList));
        Assert.Contains("Team", configuration.RxGroupLists[0].Contacts);
        Assert.Contains(new ScanMember("Near", "Team channel"), configuration.ScanLists[0].Channels);
    }

    [Fact]
    public void A_removed_contact_is_reported_where_it_is_missing()
    {
        _editor.Remove("contacts[0]");

        var problems = ConfigurationReader.Read(_editor.ToJson()).Problems;

        Assert.All(problems, problem => Assert.Equal(ProblemKind.NotFound, problem.Kind));
        Assert.Contains(First, problems.Select(problem => _editor.FindItem(problem.Path)));
        Assert.Contains("rxGroupLists[0]", problems.Select(problem => _editor.FindItem(problem.Path)));
    }

    [Theory]
    [InlineData("446,1", "446.1", null)]
    [InlineData("about 446", "about 446", ProblemKind.NumberExpected)]
    [InlineData("", "", ProblemKind.NumberExpected)]
    public void What_the_user_types_is_kept(string typed, string shown, ProblemKind? problem)
    {
        var field = Field(First, "rxFrequencyMhz");

        _editor.SetText(First, field, typed);

        Assert.Equal(shown, _editor.TextOf(First, field));
        Assert.Equal(problem, ConfigurationReader.Read(_editor.ToJson()).Problems.FirstOrDefault()?.Kind);
    }

    [Fact]
    public void An_empty_text_removes_a_value_that_is_not_needed()
    {
        var field = Field(Analogue, "rxTplHz");
        _editor.SetText(Analogue, field, "100");
        Assert.Equal("100", _editor.TextOf(Analogue, field));

        _editor.SetText(Analogue, field, " ");

        AssertSame(SampleConfigurations.Read("student-1.json"), _editor.ToJson());
    }

    [Fact]
    public void Channels_move_and_keep_their_settings()
    {
        var name = _editor.NameOf(First);

        Assert.Equal("zones[0].channels[1]", _editor.Move(First, 1));
        Assert.Equal(name, _editor.NameOf("zones[0].channels[1]"));
        Assert.Equal(First, _editor.Move(First, -1));
    }

    private static SettingsEditor Open(string sample) => new(SettingsForm.Radio, SampleConfigurations.Read(sample));

    private static void AssertSame(string expected, string actual)
    {
        var (one, two) = (Codeplugs(expected), Codeplugs(actual));
        Assert.Equal(one, two);

        // Records with lists compare the lists by reference, so the texts of the values are compared.
        static string Codeplugs(string json)
        {
            var (configuration, problems) = ConfigurationReader.Read(json);
            Assert.Empty(problems);
            return JsonSerializer.Serialize(configuration);
        }
    }

    [Fact]
    public void Every_button_of_a_hytera_radio_is_in_its_form()
    {
        var model = RadioModels.All.Single(model => model.Name == "HP785");
        var labels = SettingsForm.Of(model).SetOf("buttons").Fields.Where(field => field.IsFor(model)).Select(field => field.LabelFor(model)).ToList();

        Assert.Contains("On-Off/P2/End Short Press", labels);
        Assert.DoesNotContain("On-Off/P2/End Long Press", labels);
        Assert.Contains("Up Long Press", labels);
    }

    [Fact]
    public void Only_a_radio_with_a_password_has_the_field()
    {
        var model = RadioModels.All.Single(model => model.Name == "HP785");
        var password = SettingsForm.Of(model).SetOf("general").Fields.Single(field => field.Path == "password");

        Assert.True(password.IsFor(model));
        Assert.False(password.IsFor(model with { PasswordEntry = null }));
    }

    private SettingsField Field(string item, string path) => _editor.Form.SetOf(item).Fields.Single(field => field.Path == path);

    private void Set(string item, string path, System.Text.Json.Nodes.JsonNode value) => _editor.Set(item, Field(item, path), value);

    [Fact]
    public void Every_function_of_a_model_can_be_put_on_each_of_its_buttons()
    {
        Assert.All(RadioModels.All, model =>
        {
            var form = SettingsForm.Of(model);
            var editor = new SettingsEditor(form, form.EmptyJson);
            var buttons = form.SetOf("buttons").Fields
                .Where(field => field.Kind == SettingsKind.ButtonFunction && field.IsFor(model)).ToList();
            Assert.NotEmpty(buttons);

            foreach (var choice in SettingsField.FunctionsOf(model, function => function.ToString()))
            {
                buttons.ForEach(field => editor.Set("buttons", field, choice.Value.DeepClone()));
                Assert.Empty(Codeplug.Read(editor.ToJson(), model).Problems);
            }
        });
    }

    [Fact]
    public void A_setting_that_the_model_lacks_can_be_removed()
    {
        var model = RadioModels.All.Single(model => model.Name == "DP4400e");
        _editor.Set("buttons", _editor.Form.SetOf("buttons").Fields.Single(field => field.Path == "p1.shortPress"), "scan");
        var problem = Assert.Single(Codeplug.Read(_editor.ToJson(), model).Problems);

        _editor.Clear(problem.Path);

        Assert.Empty(Codeplug.Read(_editor.ToJson(), model).Problems);
    }

    [Theory]
    [InlineData("zones", "zones")]
    [InlineData("zones[].channels", "zones")]
    [InlineData("privacy.keys", "privacy.keys")]
    [InlineData("zones[0].channels", "zones[0]")]
    [InlineData("privacy.type", "privacy")]
    public void A_problem_of_a_whole_list_leads_to_the_list(string problem, string item) => Assert.Equal(item, _editor.FindItem(problem));

    /// <summary>The form shows its limits next to each field, and the reader decides. Both must say the same.</summary>
    [Fact]
    public void The_limits_next_to_a_field_are_those_of_the_check()
    {
        var count = 0;
        foreach (var form in new[] { SettingsForm.Radio, SettingsForm.HyteraRadio, SettingsForm.Repeater })
        {
            foreach (var set in form.Sets)
            {
                foreach (var field in set.Fields.Where(field => field.Kind is SettingsKind.Number or SettingsKind.Text
                    // The repeater uses the bands of its model here, which have their own tests.
                    && !(form == SettingsForm.Repeater && field.Path.EndsWith("FrequencyMhz"))))
                {
                    var editor = new SettingsEditor(form, form.EmptyJson);
                    Meet(editor, "", set.When);
                    var item = set.Path;
                    if (set.IsList)
                    {
                        item = editor.Add(set.Path[..^2].Replace("[]", "[0]"));
                    }
                    Meet(editor, item, field.When);
                    if (field.Kind == SettingsKind.Number)
                    {
                        var isFrequency = field.Path.EndsWith("FrequencyMhz");
                        Assert.Null(ProblemOf(field.Min!.Value)?.Kind);
                        Assert.Null(ProblemOf(field.Max!.Value)?.Kind);
                        Assert.Equal(ProblemKind.OutOfRange, ProblemOf(field.Min.Value - (field.Step ?? 1))?.Kind);
                        var above = ProblemOf(field.Max.Value + (field.Step ?? 1));
                        Assert.Equal([field.Min.Value, field.Max.Value], above!.Details);
                        Assert.Equal(field.Step is null, isFrequency);
                        if (field.Step is { } step)
                        {
                            Assert.Equal(new ConfigurationProblem(above.Path, ProblemKind.NotInSteps, field.Min, field.Max, step), ProblemOf(field.Min.Value + step / 2));
                        }
                    }
                    else if (field.MaxLength is { } length)
                    {
                        Assert.Null(ProblemOf(new string('x', length)));
                        Assert.Equal([length], ProblemOf(new string('x', length + 1))!.Details);
                    }
                    count++;

                    ConfigurationProblem? ProblemOf(System.Text.Json.Nodes.JsonNode value)
                    {
                        editor.Set(item, field, value);
                        var json = editor.ToJson();
                        // A hang time has one more limit, and a range of IDs has its own start.
                        return (form == SettingsForm.Repeater ? RepeaterCodeplug.Read(json, RepeaterModel.Slr5500).Problems : ConfigurationReader.Read(json).Problems)
                            .FirstOrDefault(problem => problem.Path == SettingsPath.Join(item, field.Path) && problem.Kind != ProblemKind.LongerThanInactivityTimer);
                    }
                }
            }
        }
        Assert.True(count > 50);
    }

    private static void Meet(SettingsEditor editor, string item, IReadOnlyList<SettingsCondition> conditions)
    {
        foreach (var condition in conditions)
        {
            var path = condition.Field[0] == '/' ? condition.Field[1..] : SettingsPath.Join(item, condition.Field);
            var set = editor.Form.Sets.Where(set => SettingsPath.PatternOf(path).StartsWith(set.Path + ".")).MaxBy(set => set.Path.Length)!;
            var field = set.Fields.Single(field => SettingsPath.Join(set.Path, field.Path) == SettingsPath.PatternOf(path));
            editor.Set(path[..^(field.Path.Length + 1)], field, condition.Values[0].DeepClone());
        }
    }
}
