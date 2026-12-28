using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Ui.Files;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Labs;

/// <summary>The lab of this visit. It stays alive while the user looks at other pages.</summary>
/// <remarks>Every change is saved in the browser after a short pause.</remarks>
public sealed class LabSession
{
    private static readonly string[] FirstModels = ["DP4400e", "DP4800e", "R7"];

    private readonly IStringLocalizer<InterfaceTexts> _texts;
    private readonly AutoSave _autoSave;
    private Task? _loading;

    public LabSession(TimeProvider clock, FileStore files, IStringLocalizer<InterfaceTexts> texts)
    {
        _texts = texts;
        Lab = new(clock);
        _autoSave = new(files, clock, "lab", () => LabFile.Of(Lab).ToJson());
    }

    public Lab Lab { get; }

    /// <summary>False when the browser blocks its storage.</summary>
    public bool IsSaved => _autoSave.IsSaved;

    /// <summary>The text of a saved lab that this version can't open, or null. It isn't overwritten without the user's wish.</summary>
    public string? UnreadableJson { get; private set; }

    /// <summary>The radio, repeater or base station that the user works with, or null when the lab is empty.</summary>
    public ILabStation? Selected
    {
        get => field is not null && Lab.Stations.Contains(field) ? field : Lab.Stations.FirstOrDefault();
        set;
    }

    /// <summary>Opens the lab of the last visit, or a new one with three radios. Only the first call does something.</summary>
    public Task LoadAsync() => _loading ??= LoadOnceAsync();

    public LabRadio AddRadio(string modelName) =>
        Lab.AddNewRadio(_texts["RadioNumber"], RadioModels.All.Single(model => model.Name == modelName));

    private async Task LoadOnceAsync()
    {
        var json = await _autoSave.LoadAsync();
        if (json is not null && LabFile.Read(json).File is { } file)
        {
            Lab.Open(file);
        }
        else
        {
            UnreadableJson = json;
            Array.ForEach(FirstModels, model => AddRadio(model));
        }
        Lab.Changed += SaveLater;
    }

    public void ForgetUnreadable()
    {
        UnreadableJson = null;
        _autoSave.Start();
    }

    private void SaveLater()
    {
        if (UnreadableJson is null)
        {
            _autoSave.Start();
        }
    }
}
