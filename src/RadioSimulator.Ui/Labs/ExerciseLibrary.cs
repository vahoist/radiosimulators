using System.Text.Json.Nodes;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Ui.Files;

namespace RadioSimulator.Ui.Labs;

/// <summary>The exercises that the user has written or opened to change. The browser keeps them.</summary>
public sealed class ExerciseLibrary
{
    private readonly List<ExerciseDraft> _drafts = [];

    /// <summary>Exercises that this version can't open. They stay in the browser for a newer one.</summary>
    private readonly List<JsonNode?> _unreadable = [];

    private readonly AutoSave _autoSave;
    private Task? _loading;

    public ExerciseLibrary(FileStore files, TimeProvider clock) =>
        _autoSave = new(files, clock, "exercises", ToSavedText);

    /// <summary>The newest one is the first.</summary>
    public IReadOnlyList<ExerciseDraft> Drafts => _drafts;

    /// <summary>False when the browser blocks its storage.</summary>
    public bool IsSaved => _autoSave.IsSaved;

    /// <summary>Reads the exercises of the last visit. Only the first call does something.</summary>
    public Task LoadAsync() => _loading ??= LoadOnceAsync();

    public ExerciseDraft? Find(string? id) => _drafts.FirstOrDefault(draft => string.Equals(draft.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Adds an exercise. It replaces the one with the same ID.</summary>
    public void Add(ExerciseDraft draft)
    {
        _drafts.RemoveAll(other => other.Id == draft.Id);
        _drafts.Insert(0, draft);
        Save();
    }

    public void Remove(ExerciseDraft draft)
    {
        _drafts.Remove(draft);
        Save();
    }

    /// <summary>Call this after every change of an exercise.</summary>
    public void Save() => _autoSave.Start();

    private async Task LoadOnceAsync()
    {
        if (await _autoSave.LoadAsync() is not { } text || JsonNode.Parse(text) is not JsonArray saved)
        {
            return;
        }
        foreach (var item in saved)
        {
            if (ExerciseDraft.Read(item) is { } draft)
            {
                _drafts.Add(draft);
            }
            else
            {
                _unreadable.Add(item);
            }
        }
    }

    private string ToSavedText() =>
        new JsonArray([.. _drafts.Select(draft => draft.ToJson()), .. _unreadable.Select(item => item?.DeepClone())]).ToJsonString();
}
