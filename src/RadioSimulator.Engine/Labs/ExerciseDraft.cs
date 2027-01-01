using System.Globalization;
using System.Text.Json.Nodes;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Programming;

namespace RadioSimulator.Engine.Labs;

/// <summary>An exercise that a teacher is writing. It can be incomplete, and only a complete one becomes a lab file.</summary>
public sealed class ExerciseDraft(string id, LabFile lab)
{
    /// <summary>A GUID. It never changes, so the results of students can be matched with their exercise.</summary>
    public string Id { get; } = id;

    public DraftText Title { get; private init; } = new();

    public DraftText Task { get; private init; } = new();

    public List<DraftText> Steps { get; private init; } = [];

    public List<DraftCheck> Checks { get; private init; } = [];

    /// <summary>The author doesn't want others to edit the exercise, so the file for students says it.</summary>
    public bool ForbidsEditing { get; set; }

    /// <summary>It comes from a file that forbids editing. It can only be started and saved as it is.</summary>
    public bool IsReadOnly { get; private init; }

    /// <summary>The lab at the start of the exercise. Every device has a key.</summary>
    public LabFile Lab
    {
        get;
        set => field = value.With(null).WithKeys(field);
    } = lab.With(null).WithKeys(null);

    /// <summary>What is missing before the exercise can be started or saved to a file. Nobody can correct a read-only one, so it has none.</summary>
    public IReadOnlyList<DraftProblem> Problems => IsReadOnly ? [] :
    [
        .. Title.IsEmpty ? [new DraftProblem(DraftProblemKind.NoTitle)] : Array.Empty<DraftProblem>(),
        .. Task.IsEmpty ? [new DraftProblem(DraftProblemKind.NoTask)] : Array.Empty<DraftProblem>(),
        .. Checks.Count == 0 ? [new DraftProblem(DraftProblemKind.NoChecks)] : Array.Empty<DraftProblem>(),
        .. Checks.Index().Select(item => item.Item.FindProblem(Lab) is { } kind ? new DraftProblem(kind, item.Index + 1) : null).OfType<DraftProblem>(),
    ];

    public static ExerciseDraft Create(LabFile lab) => new(NewId(), lab);

    /// <summary>Opens a finished exercise. Results of a student aren't a part of it.</summary>
    /// <param name="keepsId">False for a copy, which gets a new ID. An exercise without a GUID always gets one.</param>
    public static ExerciseDraft From(LabFile file, bool keepsId)
    {
        var exercise = file.Exercise ?? throw new ArgumentException("The lab has no exercise.", nameof(file));
        var draft = new ExerciseDraft(keepsId && Guid.TryParse(exercise.Id, out var id) ? id.ToString() : NewId(), file)
        {
            ForbidsEditing = exercise.IsEditingForbidden,
            IsReadOnly = exercise.IsEditingForbidden,
            Title = new(exercise.Title),
            Task = new(exercise.Task),
            Steps = [.. exercise.Steps.Select(step => new DraftText(step))],
        };
        draft.Checks.AddRange(exercise.Checks.Select(check => DraftCheck.Of(check, draft.Lab)));
        return draft;
    }

    /// <summary>A copy with a new ID.</summary>
    /// <param name="titlePattern">Gives the title of the copy, with <c>{0}</c> for the old one.</param>
    public ExerciseDraft Copy(string titlePattern)
    {
        var copy = Read(ToJson(), NewId())!;
        foreach (var language in LocalizedText.Languages.Where(language => copy.Title[language].Length > 0))
        {
            copy.Title[language] = string.Format(CultureInfo.InvariantCulture, titlePattern, copy.Title[language]);
        }
        return copy;
    }

    /// <summary>The exercise as students see it, also when it is incomplete.</summary>
    public Exercise ToExercise() => new(
        Id, Title.ToText(), Task.ToText(),
        [.. Steps.Where(step => !step.IsEmpty).Select(step => step.ToText())],
        [.. Checks.Select(check => check.ToCheck())])
    { IsEditingForbidden = ForbidsEditing };

    /// <summary>The file for students, or null while something is missing.</summary>
    public LabFile? ToFile() => Problems.Count == 0 ? Lab.With(ToExercise()) : null;

    /// <summary>The file with which the author can go on editing, or null while something is missing or for a read-only exercise.</summary>
    public LabFile? ToEditableFile() =>
        IsReadOnly || Problems.Count > 0 ? null : Lab.With(ToExercise() with { IsEditingForbidden = false });

    /// <summary>The text that keeps the draft, with everything that is still incomplete.</summary>
    public JsonObject ToJson() => new()
    {
        ["id"] = Id,
        ["forbidsEditing"] = ForbidsEditing,
        ["isReadOnly"] = IsReadOnly,
        ["title"] = Title.ToJson(),
        ["task"] = Task.ToJson(),
        ["steps"] = new JsonArray([.. Steps.Select(step => step.ToJson())]),
        ["checks"] = new JsonArray([.. Checks.Select(check => check.ToJson())]),
        ["lab"] = JsonNode.Parse(Lab.ToJson()),
    };

    /// <summary>Reads a kept draft, or gives null when this version can't open it.</summary>
    public static ExerciseDraft? Read(JsonNode? json) => Read(json, (string?)json?["id"] ?? NewId());

    private static ExerciseDraft? Read(JsonNode? json, string id) =>
        json?["lab"] is { } lab && LabFile.Read(lab.ToJsonString()).File is { } file
            ? new(id, file)
            {
                ForbidsEditing = (bool?)json["forbidsEditing"] ?? false,
                IsReadOnly = (bool?)json["isReadOnly"] ?? false,
                Title = new(json["title"]),
                Task = new(json["task"]),
                Steps = [.. ListOf(json["steps"]).Select(step => new DraftText(step))],
                Checks = [.. ListOf(json["checks"]).Select(check => new DraftCheck(check!))],
            }
            : null;

    internal static IEnumerable<JsonNode?> ListOf(JsonNode? list) => list as JsonArray ?? [];

    private static string NewId() => Guid.NewGuid().ToString();
}

/// <param name="Check">The number of the check, starting at 1, or 0.</param>
public sealed record DraftProblem(DraftProblemKind Kind, int Check = 0);

public enum DraftProblemKind
{
    NoTitle,
    NoTask,
    NoChecks,
    NoCheckText,

    /// <summary>Nothing is chosen, or the chosen device isn't in the lab.</summary>
    NoDevice,
    NoSetting,
    WrongValue,
    SameRadio,
}

/// <summary>A text that is being written. A language can be empty.</summary>
public sealed class DraftText
{
    private readonly Dictionary<string, string> _texts = [];

    public DraftText()
    {
    }

    internal DraftText(LocalizedText text) => _texts = new(text.Texts);

    internal DraftText(JsonNode? json)
    {
        foreach (var language in LocalizedText.Languages)
        {
            this[language] = (string?)json?[language] ?? "";
        }
    }

    public string this[string language]
    {
        get => _texts.GetValueOrDefault(language, "");
        set => _texts[language] = value;
    }

    public bool IsEmpty => _texts.Values.All(string.IsNullOrWhiteSpace);

    public bool IsWrittenIn(string language) => !string.IsNullOrWhiteSpace(this[language]);

    /// <summary>The text in this language or in another one. Empty when there is none.</summary>
    public string In(string language) => ToText().In(language);

    internal LocalizedText ToText() => new(LocalizedText.Languages.Where(IsWrittenIn).ToDictionary(language => language, language => this[language].Trim()));

    internal JsonObject ToJson() => new(_texts.Where(text => text.Value.Length > 0).Select(text => KeyValuePair.Create<string, JsonNode?>(text.Key, text.Value)));
}

/// <param name="Path">The place of the field in its item, such as <c>colorCode</c> or <c>side1.shortPress</c>.</param>
/// <param name="Value">The expected value. Null means that it is empty.</param>
public sealed record DraftField(string Path, JsonNode? Value);

/// <summary>A check that is being written. It keeps the fields of both kinds, so changing the kind loses nothing.</summary>
public sealed class DraftCheck
{
    private (string Key, string Json, ILookup<string, ConfigurationProblem> Problems)? _wrongValues;

    public DraftCheck()
    {
    }

    internal DraftCheck(JsonNode json)
    {
        Text = new(json["text"]);
        IsCall = (bool?)json["isCall"] ?? false;
        Device = (string?)json["device"] ?? "";
        Item = (string?)json["item"] ?? "";
        Fields = [.. ExerciseDraft.ListOf(json["fields"]).Select(field => new DraftField((string)field!["path"]!, field["value"]?.DeepClone()))];
        IsHandWritten = (bool?)json["isHandWritten"] ?? false;
        From = (string?)json["from"] ?? "";
        To = (string?)json["to"] ?? "";
        Type = Enum.TryParse<CallType>((string?)json["callType"], ignoreCase: true, out var type) ? type : null;
        Through = (string?)json["through"];
    }

    public DraftText Text { get; private init; } = new();

    /// <summary>True when it waits for a call, and false when it looks at a setting.</summary>
    public bool IsCall { get; set; }

    /// <summary>The key of the device whose settings it looks at.</summary>
    public string Device { get; set; } = "";

    /// <summary>The path of the set or item, such as <c>general</c> or <c>contacts[]</c> for any contact.</summary>
    public string Item { get; set; } = "";

    /// <summary>What the item must have.</summary>
    public List<DraftField> Fields { get; private init; } = [];

    /// <summary>The path and value come from a text editor, and the form has no field for them. Then <see cref="Item"/> is the whole path.</summary>
    public bool IsHandWritten { get; private set; }

    /// <summary>The key of the radio that calls.</summary>
    public string From { get; set; } = "";

    /// <summary>The key of the radio that hears the call.</summary>
    public string To { get; set; } = "";

    /// <summary>Null for any call.</summary>
    public CallType? Type { get; set; }

    /// <summary>The key of a repeater, or null when the way doesn't matter.</summary>
    public string? Through { get; set; }

    /// <summary>Looks at another item, so the old fields don't fit.</summary>
    public void Look(string device, string item)
    {
        (Device, Item, IsHandWritten) = (device, item, false);
        Fields.Clear();
    }

    /// <summary>Whether the lab at the start already meets this check, so the student has nothing to do for it.</summary>
    public bool IsMetAtStart(LabFile lab) =>
        ToCheck() is SettingCheck check && lab.Devices.FirstOrDefault(device => device.Key == Device) is { } device
        && check.IsMetBy(device.Json, device.Form);

    /// <summary>Opens a copy of the settings of the device, with the values that this check expects.</summary>
    /// <returns>The copy, and the set and path of the item, or null when the form has no fields for this check.</returns>
    public (SettingsEditor Editor, SettingsSet Set, string ItemPath)? OpenIn(LabFileDevice device)
    {
        if (IsCall || IsHandWritten || device.Form.Sets.FirstOrDefault(set => set.Path == SettingsPath.PatternOf(Item)) is not { } set)
        {
            return null;
        }
        var editor = new SettingsEditor(device.Form, device.Json);
        // Any item of a list is written as a new one, so its fields start with the usual values.
        var itemPath = Item.EndsWith("[]", StringComparison.Ordinal) ? editor.Add(Item[..^2].Replace("[]", "[0]", StringComparison.Ordinal)) : Item;
        foreach (var field in Fields)
        {
            if (set.Fields.FirstOrDefault(item => item.Path == field.Path) is { } known)
            {
                editor.Set(itemPath, known, field.Value?.DeepClone());
            }
        }
        return (editor, set, itemPath);
    }

    /// <summary>
    /// The expected values that the device can never have, by the rules of the programming window. A missing contact or key
    /// isn't one, because the student can add it.
    /// </summary>
    /// <returns>The problems by the paths of their fields.</returns>
    public ILookup<string, ConfigurationProblem> FindWrongValues(LabFileDevice device)
    {
        // The editor asks often, and reading all settings takes time.
        var key = $"{device.ModelName} {Item} {string.Join(' ', Fields.Select(field => $"{field.Path}={field.Value?.ToJsonString()}"))}";
        if (_wrongValues is not { } known || known.Key != key || !ReferenceEquals(known.Json, device.Json))
        {
            _wrongValues = known = (key, device.Json, Find());
        }
        return known.Problems;

        ILookup<string, ConfigurationProblem> Find()
        {
            var opened = OpenIn(device);
            var problems = opened is null ? [] : device.Check(opened.Value.Editor.ToJson());
            return (from field in Fields
                    from problem in problems
                    where opened is not null && problem.Path == SettingsPath.Join(opened.Value.ItemPath, field.Path) && IsWrongValue(problem.Kind)
                    select (field.Path, problem)).ToLookup(item => item.Path, item => item.problem);
        }
    }

    /// <summary>These kinds are about the value itself, not about other settings or other items.</summary>
    private static bool IsWrongValue(ProblemKind kind) => kind is ProblemKind.OutOfRange or ProblemKind.NotInSteps or ProblemKind.NumberExpected
        or ProblemKind.TooLong or ProblemKind.FourDigitsExpected or ProblemKind.SideButtonDigitsExpected or ProblemKind.HexKeyExpected
        or ProblemKind.LongHexKeyExpected or ProblemKind.RasKeyExpected or ProblemKind.OctalCodeExpected or ProblemKind.OutOfBand;

    internal static DraftCheck Of(ExerciseCheck check, LabFile lab)
    {
        if (check is CallCheck call)
        {
            return new() { Text = new(call.Text), IsCall = true, From = call.From, To = call.To, Type = call.Type, Through = call.Through };
        }
        var setting = (SettingCheck)check;
        var form = lab.Devices.FirstOrDefault(device => device.Key == setting.Device)?.Form;
        var (item, fields) = form is null ? (null, []) : Split(form, setting.Path, setting.Value);
        return new()
        {
            Text = new(setting.Text),
            Device = setting.Device,
            Item = item ?? setting.Path,
            Fields = item is null ? [new("", setting.Value?.DeepClone())] : fields,
            IsHandWritten = item is null,
        };
    }

    internal DraftProblemKind? FindProblem(LabFile lab)
    {
        if (IsCall)
        {
            var radios = lab.Devices.Where(device => device.Model is not null).Select(device => device.Key).ToHashSet();
            return !radios.Contains(From) || !radios.Contains(To) || (Through is not null && lab.Devices.All(device => device.Key != Through)) ? DraftProblemKind.NoDevice
                : From == To ? DraftProblemKind.SameRadio
                : Text.IsEmpty ? DraftProblemKind.NoCheckText : null;
        }
        if (lab.Devices.FirstOrDefault(device => device.Key == Device) is not { } found)
        {
            return DraftProblemKind.NoDevice;
        }
        return Item.Length == 0 || Fields.Count == 0 ? DraftProblemKind.NoSetting
            : !IsHandWritten && (Fields.Any(field => !IsPossible(found.Form, field)) || FindWrongValues(found).Count > 0) ? DraftProblemKind.WrongValue
            : Text.IsEmpty ? DraftProblemKind.NoCheckText : null;
    }

    internal ExerciseCheck ToCheck()
    {
        if (IsCall)
        {
            return new CallCheck(Text.ToText(), From, To, Type, Through);
        }
        if (IsHandWritten || Fields.Count != 1)
        {
            var value = IsHandWritten ? Fields[0].Value?.DeepClone() : new JsonObject();
            foreach (var field in IsHandWritten ? [] : Fields)
            {
                var parts = field.Path.Split('.');
                var parent = (JsonObject)value!;
                foreach (var part in parts[..^1])
                {
                    parent = (JsonObject)(parent[part] ??= new JsonObject());
                }
                parent[parts[^1]] = field.Value?.DeepClone();
            }
            return new SettingCheck(Text.ToText(), Device, Item, value);
        }
        return new SettingCheck(Text.ToText(), Device, SettingsPath.Join(Item, Fields[0].Path), Fields[0].Value?.DeepClone());
    }

    internal JsonObject ToJson() => new()
    {
        ["text"] = Text.ToJson(),
        ["isCall"] = IsCall,
        ["device"] = Device,
        ["item"] = Item,
        ["fields"] = new JsonArray([.. Fields.Select(field => new JsonObject { ["path"] = field.Path, ["value"] = field.Value?.DeepClone() })]),
        ["isHandWritten"] = IsHandWritten,
        ["from"] = From,
        ["to"] = To,
        ["callType"] = Type is { } type ? FieldReader.NameOf(type) : null,
        ["through"] = Through,
    };

    /// <summary>Finds the item and the fields that a path and a value of a file mean.</summary>
    private static (string? Item, List<DraftField> Fields) Split(SettingsForm form, string path, JsonNode? value)
    {
        var pattern = SettingsPath.PatternOf(path);
        foreach (var set in form.Sets)
        {
            if (set.Path == pattern && value is JsonObject item)
            {
                var fields = Flatten(set, item, "").ToList();
                return fields.Count > 0 && fields.All(field => field is not null) ? (path, [.. fields.OfType<DraftField>()]) : (null, []);
            }
            if (set.Fields.FirstOrDefault(field => SettingsPath.Join(set.Path, field.Path) == pattern) is { } found)
            {
                return (path[..^(found.Path.Length + 1)], [new(found.Path, value?.DeepClone())]);
            }
        }
        return (null, []);
    }

    /// <returns>Null for a part that isn't a field.</returns>
    private static IEnumerable<DraftField?> Flatten(SettingsSet set, JsonObject item, string parent) => item.SelectMany(part =>
    {
        var path = SettingsPath.Join(parent, part.Key);
        return set.Fields.Any(field => field.Path == path) ? [new DraftField(path, part.Value?.DeepClone())]
            : part.Value is JsonObject inner ? Flatten(set, inner, path)
            : [null];
    });

    /// <summary>A number can be a wrong text, or be outside its limits. The other fields offer only correct values.</summary>
    private bool IsPossible(SettingsForm form, DraftField field)
    {
        if (form.Sets.FirstOrDefault(set => set.Path == SettingsPath.PatternOf(Item))?.Fields.FirstOrDefault(item => item.Path == field.Path) is not { } known)
        {
            return false;
        }
        return known.Kind != SettingsKind.Number || field.Value is null || known.Choices.Any(choice => JsonNode.DeepEquals(choice.Value, field.Value))
            || (decimal.TryParse(field.Value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && !(number < known.Min) && !(number > known.Max));
    }
}
