using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RadioSimulator.Engine.Programming;

/// <summary>
/// Changes the text of a configuration field by field. Wrong values are kept, so that the user sees and fixes them.
/// </summary>
public sealed class SettingsEditor
{
    private const string NameField = "name";
    private const string ZonesPath = "zones[]";
    private const string ChannelsPath = "zones[].channels[]";

    private static readonly JsonSerializerOptions Layout = new()
    {
        WriteIndented = true,
        // Names in Ukrainian and Russian stay readable in the file.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly JsonObject _document;

    /// <param name="json">A configuration that has been read without problems, or an earlier result of <see cref="ToJson"/>.</param>
    public SettingsEditor(SettingsForm form, string json)
    {
        Form = form;
        _document = (JsonObject)JsonNode.Parse(
            json, documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })!;
    }

    public SettingsForm Form { get; }

    public string ToJson() => _document.ToJsonString(Layout);

    /// <summary>The paths of all items that a set has now. A set that isn't a list has one.</summary>
    public IReadOnlyList<string> ItemsOf(SettingsSet set)
    {
        IEnumerable<string> paths = [""];
        foreach (var part in set.Path.Split("[]", StringSplitOptions.RemoveEmptyEntries))
        {
            var list = part.TrimStart('.');
            paths = paths.Select(path => SettingsPath.Join(path, list));
            if (set.IsList)
            {
                paths = paths.SelectMany(path => Enumerable.Range(0, CountOf(path)).Select(index => $"{path}[{index}]"));
            }
        }
        return [.. paths];
    }

    public int CountOf(string listPath) => SettingsPath.Find(_document, listPath) is JsonArray list ? list.Count : 0;

    /// <summary>The value in the file, or the one that the radio uses without it. Null when there is neither.</summary>
    public JsonNode? ValueOf(string itemPath, SettingsField field) =>
        SettingsPath.Find(_document, SettingsPath.Join(itemPath, field.Path)) ?? field.Default;

    /// <summary>The value as the user reads and types it.</summary>
    public string TextOf(string itemPath, SettingsField field) => ValueOf(itemPath, field) switch
    {
        null => "",
        JsonValue value when value.TryGetValue(out string? text) => text,
        { } value => value.ToJsonString(),
    };

    public string NameOf(string itemPath) => SettingsPath.Find(_document, SettingsPath.Join(itemPath, NameField))?.ToString() ?? "";

    /// <summary>The names that a reference can use.</summary>
    /// <param name="listPath">A path with <c>[]</c> at the end.</param>
    public IReadOnlyList<string> NamesIn(string listPath) => [.. PathsOf(listPath).Select(NameOf)];

    /// <summary>The names of the contacts that are groups.</summary>
    public IReadOnlyList<string> GroupNames =>
        [.. PathsOf("contacts[]").Where(path => SettingsPath.Find(_document, $"{path}.callType")?.ToString() == "group").Select(NameOf)];

    /// <summary>The zone and name of every channel.</summary>
    public IReadOnlyList<(string Zone, string Channel)> ChannelNames =>
        [.. PathsOf(ChannelsPath).Select(path => (NameOf(SettingsPath.ListOf(path)[..^".channels".Length]), NameOf(path)))];

    public bool IsVisible(string itemPath, SettingsField field) => Holds(itemPath, field.When);

    public bool IsVisible(SettingsSet set) => Holds("", set.When);

    public IReadOnlyList<SettingsChoice> ChoicesOf(string itemPath, SettingsField field) =>
        [.. field.Choices.Where(choice => Holds(itemPath, choice.When))];

    /// <summary>Changes one field. Fields that lose their meaning go away, and references follow a new name.</summary>
    /// <param name="value">Null removes the value.</param>
    public void Set(string itemPath, SettingsField field, JsonNode? value)
    {
        if (field.Path == NameField)
        {
            FollowName(itemPath, NameOf(itemPath), value?.ToString() ?? "");
        }
        Write(itemPath, field.Path, value);
        CleanUp();
    }

    /// <summary>Changes a field to what the user typed. A text that isn't a number is kept, and then reported as a problem.</summary>
    public void SetText(string itemPath, SettingsField field, string text)
    {
        text = text.Trim();
        // A comma is the decimal sign in Ukrainian and Russian.
        JsonNode? value = text.Length == 0 && !field.IsRequired ? null
            : field.Kind == SettingsKind.Number && decimal.TryParse(
                text.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                ? JsonValue.Create(number)
                : JsonValue.Create(text);
        Set(itemPath, field, value);
    }

    /// <summary>Adds an item to the end of a list.</summary>
    /// <param name="listPath">For example <c>zones[0].channels</c>.</param>
    /// <returns>The path of the new item.</returns>
    public string Add(string listPath)
    {
        var set = Form.SetOf($"{listPath}[0]");
        var item = JsonNode.Parse(set.NewItemJson!)!;
        var names = Enumerable.Range(0, CountOf(listPath)).Select(index => NameOf($"{listPath}[{index}]")).ToHashSet();
        item[NameField] = Enumerable.Range(1, int.MaxValue)
            .Select(number => string.Format(CultureInfo.InvariantCulture, set.ItemName!, number))
            .First(name => !names.Contains(name));
        if (item["id"] is not null)
        {
            // Every key has its own ID (CPS 2.10.3.5 and 2.10.4.4).
            var ids = Enumerable.Range(0, CountOf(listPath)).Select(index => SettingsPath.Find(_document, $"{listPath}[{index}].id")?.ToJsonString()).ToHashSet();
            item["id"] = Enumerable.Range(1, int.MaxValue).First(id => !ids.Contains(id.ToString(CultureInfo.InvariantCulture)));
        }
        GetOrAddList(listPath).Add(item);
        return $"{listPath}[{CountOf(listPath) - 1}]";
    }

    /// <summary>Removes an item. References to it stay, and are reported as problems.</summary>
    public void Remove(string itemPath) =>
        GetOrAddList(SettingsPath.ListOf(itemPath)).RemoveAt(SettingsPath.LastIndex(itemPath));

    /// <summary>Moves an item up or down in its list.</summary>
    /// <returns>The new path, or the old one when the item is already at the end.</returns>
    public string Move(string itemPath, int steps)
    {
        var listPath = SettingsPath.ListOf(itemPath);
        var (from, to) = (SettingsPath.LastIndex(itemPath), SettingsPath.LastIndex(itemPath) + steps);
        if (to < 0 || to >= CountOf(listPath))
        {
            return itemPath;
        }
        var list = GetOrAddList(listPath);
        var item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);
        return $"{listPath}[{to}]";
    }

    /// <summary>Finds the item that a problem belongs to.</summary>
    /// <returns>The path of the item, of its list or of its set, or null when the problem is in no set.</returns>
    public string? FindItem(string problemPath) => FindList(problemPath) is { } list ? list.Path[..list.Path.IndexOf("[]", StringComparison.Ordinal)] : Form.Sets
        .SelectMany(ItemsOf)
        .Where(item => problemPath == item || problemPath.StartsWith(item + ".", StringComparison.Ordinal))
        .MaxBy(item => item.Length);

    /// <summary>The set whose whole list a problem is about, such as too many zones, or null. The list of one zone isn't a whole set.</summary>
    public SettingsSet? FindList(string problemPath) => Form.Sets.FirstOrDefault(set => set.Path == $"{problemPath}[]");

    /// <summary>Removes a value that the form has no field for.</summary>
    /// <param name="problemPath">The path of the value.</param>
    public void Clear(string problemPath)
    {
        Write("", problemPath, null);
        CleanUp();
    }

    private IReadOnlyList<string> PathsOf(string listPath) => ItemsOf(Form.Sets.Single(set => set.Path == listPath));

    private bool Holds(string itemPath, IReadOnlyList<SettingsCondition> conditions) => conditions.All(condition =>
    {
        var isAbsolute = condition.Field[0] == '/';
        var path = isAbsolute ? condition.Field[1..] : SettingsPath.Join(itemPath, condition.Field);
        var value = SettingsPath.Find(_document, path) ?? Form.DefaultOf(SettingsPath.PatternOf(path));
        return condition.Values.Any(expected => JsonNode.DeepEquals(expected, value));
    });

    private void Write(string itemPath, string fieldPath, JsonNode? value)
    {
        var path = SettingsPath.Join(itemPath, fieldPath);
        var end = path.LastIndexOf('.');
        var parent = GetOrAddObject(path[..end]);
        if (value is null)
        {
            parent.Remove(path[(end + 1)..]);
        }
        else
        {
            parent[path[(end + 1)..]] = value;
        }
    }

    private JsonObject GetOrAddObject(string path)
    {
        if (SettingsPath.Find(_document, path) is JsonObject existing)
        {
            return existing;
        }
        var end = path.LastIndexOf('.');
        var parent = end < 0 ? _document : GetOrAddObject(path[..end]);
        var added = new JsonObject();
        parent[path[(end + 1)..]] = added;
        return added;
    }

    private JsonArray GetOrAddList(string path)
    {
        if (SettingsPath.Find(_document, path) is JsonArray existing)
        {
            return existing;
        }
        var added = new JsonArray();
        var end = path.LastIndexOf('.');
        (end < 0 ? _document : GetOrAddObject(path[..end]))[path[(end + 1)..]] = added;
        return added;
    }

    /// <summary>Removes hidden values, and fills required ones that have appeared. One change can cause another.</summary>
    private void CleanUp()
    {
        var hasChanged = true;
        while (hasChanged)
        {
            hasChanged = false;
            foreach (var set in Form.Sets)
            {
                if (set.IsList && !IsVisible(set) && _document[set.Path.Split('.')[0]] is JsonObject parent)
                {
                    hasChanged |= parent.Remove(set.Path.Split('.')[1].TrimEnd('[', ']'));
                    continue;
                }
                foreach (var item in ItemsOf(set))
                {
                    foreach (var field in set.Fields)
                    {
                        hasChanged |= CleanUp(item, field);
                    }
                }
            }
        }
    }

    private bool CleanUp(string item, SettingsField field)
    {
        var value = SettingsPath.Find(_document, SettingsPath.Join(item, field.Path));
        var isVisible = IsVisible(item, field);
        if (isVisible && value is null && field.Initial is not null)
        {
            Write(item, field.Path, field.Initial.DeepClone());
            return true;
        }
        var isLostChoice = value is not null
            && field.Choices.Any(choice => JsonNode.DeepEquals(choice.Value, value))
            && !ChoicesOf(item, field).Any(choice => JsonNode.DeepEquals(choice.Value, value));
        if (value is not null && (!isVisible || isLostChoice))
        {
            Write(item, field.Path, null);
            return true;
        }
        return false;
    }

    /// <summary>A reference is a name in the file, but the user thinks of the item. So it follows a new name.</summary>
    private void FollowName(string itemPath, string oldName, string newName)
    {
        var listPath = SettingsPath.PatternOf(itemPath);
        if (!listPath.EndsWith(']') || oldName.Length == 0 || newName.Length == 0)
        {
            return;
        }
        // With two equal names, nobody can tell which item a reference means.
        var list = SettingsPath.ListOf(itemPath);
        if (Enumerable.Range(0, CountOf(list)).Count(index => NameOf($"{list}[{index}]") == oldName) > 1)
        {
            return;
        }

        foreach (var set in Form.Sets)
        {
            foreach (var field in set.Fields.Where(field => field.RefersTo is not null))
            {
                foreach (var value in ItemsOf(set).Select(item => SettingsPath.Find(_document, SettingsPath.Join(item, field.Path))).ToList())
                {
                    FollowName(value, field, listPath, itemPath, oldName, newName);
                }
            }
        }
    }

    private void FollowName(JsonNode? value, SettingsField field, string listPath, string itemPath, string oldName, string newName)
    {
        if (field.Kind == SettingsKind.Channels)
        {
            var zone = listPath == ChannelsPath ? NameOf(SettingsPath.ListOf(itemPath)[..^".channels".Length]) : null;
            foreach (var member in (value as JsonArray ?? []).OfType<JsonObject>())
            {
                if (listPath == ZonesPath && member["zone"]?.ToString() == oldName)
                {
                    member["zone"] = newName;
                }
                else if (zone is not null && member["zone"]?.ToString() == zone && member["channel"]?.ToString() == oldName)
                {
                    member["channel"] = newName;
                }
            }
        }
        else if (field.RefersTo == listPath)
        {
            if (value is JsonArray names)
            {
                foreach (var name in names.Where(name => name?.ToString() == oldName).ToList())
                {
                    name!.ReplaceWith(newName);
                }
            }
            else if (value?.ToString() == oldName)
            {
                value.ReplaceWith(newName);
            }
        }
    }
}
