using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Repeaters;
using RadioSimulator.Ui.Files;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Labs;

/// <summary>The lab of this visit. It stays alive while the user looks at other pages.</summary>
/// <remarks>Every change is saved in the browser after a short pause.</remarks>
public sealed class LabSession
{
    private static readonly string[] FirstModels = ["DP4400e", "DP4800e", "R7"];

    private readonly IStringLocalizer<InterfaceTexts> _texts;
    private readonly TimeProvider _clock;
    private readonly AutoSave _autoSave;
    private Task? _loading;

    public LabSession(TimeProvider clock, FileStore files, IStringLocalizer<InterfaceTexts> texts)
    {
        _texts = texts;
        _clock = clock;
        Lab = new(clock);
        _autoSave = new(files, clock, "lab", () => CurrentJson);
    }

    public Lab Lab { get; }

    /// <summary>The text of the lab as it is now, with the results of its exercise.</summary>
    public string CurrentJson => LabFile.Of(Lab).ToJson();

    /// <summary>A name for a file with the lab.</summary>
    public string FileName => $"lab-{_clock.GetLocalNow():yyyy-MM-dd}{LabFile.Extension}";

    /// <summary>The width of the map in kilometres, as the user has set it.</summary>
    public double MapWidth { get; set; } = 20;

    /// <summary>False when the browser blocks its storage.</summary>
    public bool IsSaved => _autoSave.IsSaved;

    /// <summary>The text of a saved lab that this version can't open, or null. It isn't overwritten without the user's wish.</summary>
    public string? UnreadableJson { get; private set; }

    /// <summary>The devices of the saved lab that this version no longer has, until the user has read about them.</summary>
    public IReadOnlyList<string> RemovedDevices { get; private set; } = [];

    /// <summary>The radio or repeater that the user works with, or null when the lab is empty.</summary>
    public ILabStation? Selected
    {
        get => field is not null && Lab.Stations.Contains(field) ? field : Lab.Stations.FirstOrDefault();
        set;
    }

    /// <summary>Opens the lab of the last visit, or a new one with three radios. Only the first call does something.</summary>
    public Task LoadAsync() => _loading ??= LoadOnceAsync();

    /// <summary>The settings that a new device gets when the user doesn't program it.</summary>
    public string DefaultSettingsOf(string modelName) =>
        RadioModels.All.FirstOrDefault(model => model.Name == modelName) is { } model ? Lab.NewRadioCodeplug(_texts["RadioNumber"], model).Json
        : RepeaterCodeplug.Sample.Json;

    /// <summary>Adds a device with a free name. It is on the map when there is room.</summary>
    /// <param name="json">Settings without problems, or null for the default ones.</param>
    public ILabStation AddDevice(string modelName, string? json = null)
    {
        if (RadioModels.All.FirstOrDefault(model => model.Name == modelName) is { } radio)
        {
            return Lab.AddNewRadio(_texts["RadioNumber"], radio, json is null ? null : Codeplug.Read(json, radio).Codeplug);
        }
        return Lab.AddNewRepeater(_texts["RepeaterNumber"], json is null ? null : RepeaterCodeplug.Read(json, RepeaterModel.Slr5500).Codeplug);
    }

    private async Task LoadOnceAsync()
    {
        var json = await _autoSave.LoadAsync();
        if (json is not null && LabFile.Read(json).File is { } file)
        {
            Lab.Open(file);
            RemovedDevices = file.RemovedDevices;
        }
        else
        {
            UnreadableJson = json;
            Array.ForEach(FirstModels, model => AddDevice(model));
        }
        Lab.Changed += SaveLater;
    }

    /// <summary>The user has read about the removed devices, so the lab is saved without them.</summary>
    public void ForgetRemoved()
    {
        RemovedDevices = [];
        _autoSave.Start();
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
