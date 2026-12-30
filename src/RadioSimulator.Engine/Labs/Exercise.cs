using System.Globalization;
using System.Text.Json.Nodes;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Programming;

namespace RadioSimulator.Engine.Labs;

/// <summary>A task that a teacher gives with a lab. The lab checks by itself what the student has done. The format is in docs/lab-format.md.</summary>
/// <param name="Id">The name of an exercise that comes with the simulator, or null.</param>
/// <param name="Task">What is wrong or missing in the lab.</param>
/// <param name="Steps">What the student does, in order. It can be empty.</param>
public sealed record Exercise(
    string? Id, LocalizedText Title, LocalizedText Task, IReadOnlyList<LocalizedText> Steps, IReadOnlyList<ExerciseCheck> Checks)
{
    internal const int MaxTextLength = 2000;

    /// <summary>When every check was met for the first time, or null. Later changes don't take it back.</summary>
    public DateTimeOffset? CompletedAt { get; internal set; }

    internal static Exercise Read(FieldReader file)
    {
        var exercise = new Exercise(
            file.OptionalText("id", MaxTextLength),
            file.Object("title", LocalizedText.Read),
            file.Object("task", LocalizedText.Read),
            file.Objects("steps", LocalizedText.Read),
            file.Objects("checks", ExerciseCheck.Read))
        { CompletedAt = ReadTime(file, "completedAt") };
        if (exercise.Checks.Count == 0)
        {
            file.Report("checks", ProblemKind.Missing);
        }
        return exercise;
    }

    internal JsonObject ToJson()
    {
        var json = new JsonObject();
        if (Id is not null)
        {
            json["id"] = Id;
        }
        json["title"] = Title.ToJson();
        json["task"] = Task.ToJson();
        json["steps"] = new JsonArray([.. Steps.Select(step => step.ToJson())]);
        json["checks"] = new JsonArray([.. Checks.Select(check => check.ToJson())]);
        WriteTime(json, "completedAt", CompletedAt);
        return json;
    }

    internal void Update(Lab lab, IEnumerable<LabCall> calls, DateTimeOffset now)
    {
        var active = calls.ToList();
        foreach (var check in Checks)
        {
            check.Update(lab, active, now);
        }
        if (CompletedAt is null && Checks.All(check => check.IsMet))
        {
            CompletedAt = now;
        }
    }

    internal static DateTimeOffset? ReadTime(FieldReader file, string field)
    {
        if (!file.Has(field))
        {
            return null;
        }
        if (DateTimeOffset.TryParseExact(file.Text(field, MaxTextLength), "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return time;
        }
        file.Report(field, ProblemKind.NotAllowed, default(DateTimeOffset).ToString("O", CultureInfo.InvariantCulture));
        return null;
    }

    internal static void WriteTime(JsonObject json, string field, DateTimeOffset? time)
    {
        if (time is { } value)
        {
            json[field] = value.ToString("O", CultureInfo.InvariantCulture);
        }
    }
}

/// <summary>A text of a teacher, in one or more languages.</summary>
public sealed record LocalizedText(IReadOnlyDictionary<string, string> Texts)
{
    /// <summary>In this order, another language replaces a missing one.</summary>
    private static readonly string[] Languages = ["en", "uk", "ru"];

    /// <param name="language">A code of two letters.</param>
    public string In(string language) =>
        Texts.GetValueOrDefault(language) ?? Languages.Select(other => Texts.GetValueOrDefault(other)).OfType<string>().First();

    internal static LocalizedText Read(FieldReader file)
    {
        var texts = Languages.Where(file.Has).ToDictionary(language => language, language => file.Text(language, Exercise.MaxTextLength));
        if (texts.Count == 0)
        {
            file.Report(Languages[0], ProblemKind.Missing);
        }
        return new(texts);
    }

    internal JsonObject ToJson() => new(Texts.Select(text => KeyValuePair.Create<string, JsonNode?>(text.Key, text.Value)));
}

/// <summary>One thing that the lab checks.</summary>
/// <param name="Text">What the student reads about it.</param>
public abstract record ExerciseCheck(LocalizedText Text)
{
    public bool IsMet { get; private protected set; }

    /// <summary>The keys of the devices that it is about.</summary>
    public abstract IEnumerable<string> Devices { get; }

    internal static ExerciseCheck Read(FieldReader file)
    {
        var text = file.Object("text", LocalizedText.Read);
        return file.Has("setting") ? file.Object("setting", setting => SettingCheck.Read(setting, text))
            : file.Object("call", call => CallCheck.Read(call, text)) with { PassedAt = Exercise.ReadTime(file, "passedAt") };
    }

    internal abstract void Update(Lab lab, IReadOnlyList<LabCall> calls, DateTimeOffset now);

    internal abstract JsonObject ToJson();

    private protected static ILabStation? Find(Lab lab, string key) => lab.Devices.FirstOrDefault(device => device.Key == key);
}

/// <summary>A device has a value in its settings now.</summary>
/// <param name="Path">For example <c>zones[0].channels[0].colorCode</c>. <c>[]</c> stands for any item of a list.</param>
/// <param name="Value">An object only has to have the same fields as this one, so an item can have more of them.</param>
public sealed record SettingCheck(LocalizedText Text, string Device, string Path, JsonNode Value) : ExerciseCheck(Text)
{
    // The lab updates often, and the settings change seldom.
    private string? _checkedJson;

    public override IEnumerable<string> Devices => [Device];

    internal static SettingCheck Read(FieldReader file, LocalizedText text)
    {
        var path = file.Text("path", Exercise.MaxTextLength);
        if (path.Length > 0 && !IsKnown(SettingsPath.PatternOf(path)))
        {
            file.Report("path", ProblemKind.NotFound, path);
        }
        return new(text, file.Text("device", LabFile.MaxNameLength), path, JsonNode.Parse(file.NestedJson("value") ?? "0")!);
    }

    internal override void Update(Lab lab, IReadOnlyList<LabCall> calls, DateTimeOffset now)
    {
        var (json, form) = Find(lab, Device) switch
        {
            LabRadio radio => (radio.Codeplug.Json, SettingsForm.Of(radio.Radio.Model)),
            LabRepeater repeater => (repeater.Codeplug.Json, SettingsForm.Repeater),
            _ => (null, SettingsForm.Radio),
        };
        if (ReferenceEquals(json, _checkedJson))
        {
            return;
        }
        _checkedJson = json;
        IsMet = json is not null && SettingsPath.FindAll(LabFile.ParseConfiguration(json), Path)
            .Any(found => Fits(found ?? form.DefaultOf(SettingsPath.PatternOf(Path)), Value));
    }

    internal override JsonObject ToJson() => new()
    {
        ["text"] = Text.ToJson(),
        ["setting"] = new JsonObject { ["device"] = Device, ["path"] = Path, ["value"] = Value.DeepClone() },
    };

    private static bool IsKnown(string pattern) => new[] { SettingsForm.Radio, SettingsForm.HyteraRadio, SettingsForm.Repeater }
        .Any(form => form.Sets.Any(set => set.Path == pattern || set.Fields.Any(field => SettingsPath.Join(set.Path, field.Path) == pattern)));

    private static bool Fits(JsonNode? found, JsonNode? expected) => expected is JsonObject fields
        ? found is JsonObject item && fields.All(field => Fits(item[field.Key], field.Value))
        : JsonNode.DeepEquals(found, expected);
}

/// <summary>A device has heard a call. It stays met after the call.</summary>
/// <param name="Type">Null for any call.</param>
/// <param name="Through">The repeater that sends the call on, or null when the way doesn't matter.</param>
public sealed record CallCheck(LocalizedText Text, string From, string To, CallType? Type, string? Through) : ExerciseCheck(Text)
{
    public DateTimeOffset? PassedAt
    {
        get;
        internal set
        {
            field = value;
            IsMet = value is not null;
        }
    }

    public override IEnumerable<string> Devices => Through is null ? [From, To] : [From, To, Through];

    internal static CallCheck Read(FieldReader file, LocalizedText text) => new(
        text,
        file.Text("from", LabFile.MaxNameLength),
        file.Text("to", LabFile.MaxNameLength),
        file.Has("callType") ? file.Choice<CallType>("callType") : null,
        file.OptionalText("through", LabFile.MaxNameLength));

    internal override void Update(Lab lab, IReadOnlyList<LabCall> calls, DateTimeOffset now)
    {
        if (PassedAt is null && calls.Any(IsWanted))
        {
            PassedAt = now;
        }
    }

    internal override JsonObject ToJson()
    {
        var call = new JsonObject { ["from"] = From, ["to"] = To };
        if (Type is { } type)
        {
            call["callType"] = FieldReader.NameOf(type);
        }
        if (Through is not null)
        {
            call["through"] = Through;
        }
        var json = new JsonObject { ["text"] = Text.ToJson(), ["call"] = call };
        Exercise.WriteTime(json, "passedAt", PassedAt);
        return json;
    }

    private bool IsWanted(LabCall call) =>
        !call.Signal.IsEmergency
        && call.Caller.Key == From
        && (Type is null || call.Signal.Target?.CallType == Type)
        && (Through is null || call.Relays.Any(relay => relay.Station.Key == Through))
        && call.Receptions.Any(item => item.Key.Key == To && item.Value is { IsHeard: true, IsScrambled: false });
}

/// <summary>The exercises that come with the simulator. Each one is a lab file.</summary>
public static class SampleExercises
{
    public static IReadOnlyList<string> Ids { get; } = ["private-call", "color-code", "repeater"];

    /// <summary>Reads the file again each time, so an exercise always starts without results.</summary>
    public static LabFile Read(string id)
    {
        using var stream = typeof(SampleExercises).Assembly.GetManifestResourceStream($"Exercises/{id}.json")
            ?? throw new ArgumentException($"There is no exercise named {id}.", nameof(id));
        using var reader = new StreamReader(stream);
        var (file, problems) = LabFile.Read(reader.ReadToEnd());
        return file ?? throw new InvalidDataException($"{id}: {problems[0].Path} {problems[0].Kind}");
    }
}
