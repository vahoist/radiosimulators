using Microsoft.JSInterop;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Ui.Files;

namespace RadioSimulator.Ui.Labs;

/// <summary>The lab of this visit. It stays alive while the user looks at other pages.</summary>
/// <remarks>Every change is saved in the browser after a short pause.</remarks>
public sealed class LabSession(TimeProvider clock, FileStore files)
{
    private const string StorageKey = "lab";
    private static readonly TimeSpan SavePause = TimeSpan.FromSeconds(0.5);

    private string? _savedJson;
    private ITimer? _saveTimer;
    private Task? _loading;

    public Lab Lab { get; } = new(clock);

    /// <summary>False when the browser blocks its storage.</summary>
    public bool IsSaved { get; private set; } = true;

    /// <summary>The text of a saved lab that this version can't open, or null. It isn't overwritten without the user's wish.</summary>
    public string? UnreadableJson { get; private set; }

    /// <summary>The radio that the user works with, or null when the lab is empty.</summary>
    public LabRadio? Selected
    {
        get => field is not null && Lab.Radios.Contains(field) ? field : Lab.Radios.FirstOrDefault();
        set;
    }

    /// <summary>Opens the lab of the last visit. Only the first call does something.</summary>
    /// <param name="fill">Fills the lab when nothing is saved.</param>
    public Task LoadAsync(Action<Lab> fill) => _loading ??= LoadOnceAsync(fill);

    private async Task LoadOnceAsync(Action<Lab> fill)
    {
        try
        {
            _savedJson = await files.ReadAsync(StorageKey);
        }
        catch (JSException)
        {
            IsSaved = false;
        }

        if (_savedJson is not null && LabFile.Read(_savedJson).File is { } file)
        {
            Lab.Open(file);
        }
        else
        {
            UnreadableJson = _savedJson;
            fill(Lab);
        }
        Lab.Changed += SaveLater;
    }

    public void ForgetUnreadable()
    {
        UnreadableJson = null;
        SaveLater();
    }

    private void SaveLater()
    {
        if (UnreadableJson is not null)
        {
            return;
        }
        _saveTimer ??= clock.CreateTimer(_ => _ = SaveAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _saveTimer.Change(SavePause, Timeout.InfiniteTimeSpan);
    }

    private async Task SaveAsync()
    {
        var json = LabFile.Of(Lab).ToJson();
        if (json == _savedJson)
        {
            return;
        }

        try
        {
            await files.WriteAsync(StorageKey, json);
            _savedJson = json;
            IsSaved = true;
        }
        catch (JSException)
        {
            IsSaved = false;
        }
    }
}
