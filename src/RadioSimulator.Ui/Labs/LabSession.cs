using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Localization;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Repeaters;
using RadioSimulator.Ui.Files;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Labs;

/// <summary>The lab of this visit. It stays alive while the user looks at other pages.</summary>
/// <remarks>
/// Every change is saved in the browser after a short pause. The lab holds one of three things: the user's own devices, one
/// exercise, or the start of an exercise that the user writes. The own devices wait during the other two, and come back.
/// </remarks>
public sealed class LabSession
{
    private static readonly string[] FirstModels = ["DP4400e", "DP4800e", "R7"];

    private readonly IStringLocalizer<InterfaceTexts> _texts;
    private readonly TimeProvider _clock;
    private readonly ExerciseLibrary _library;
    private readonly AutoSave _autoSave;
    private readonly AutoSave _backgroundSave;
    private Task? _loading;

    /// <summary>The user's own lab while the lab holds something else, or null.</summary>
    private string? _ownJson;

    /// <summary>The exercise before the student has changed anything, or null when it isn't known.</summary>
    private string? _startJson;

    public LabSession(TimeProvider clock, FileStore files, IStringLocalizer<InterfaceTexts> texts, ExerciseLibrary library)
    {
        _library = library;
        _texts = texts;
        _clock = clock;
        Lab = new(clock);
        _autoSave = new(files, clock, "lab", () => CurrentJson);
        _backgroundSave = new(files, clock, "lab-background", ToBackgroundText);
    }

    public Lab Lab { get; }

    /// <summary>The text of the lab as it is now, with the results of its exercise.</summary>
    public string CurrentJson => LabFile.Of(Lab).ToJson();

    /// <summary>A name for a file with the lab. The result of an exercise has its title.</summary>
    public string FileName => FileNameOf(Lab.Exercise is { } exercise
        ? $"{exercise.Title.In(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)}-{_clock.GetLocalNow():yyyy-MM-dd}"
        : $"lab-{_clock.GetLocalNow():yyyy-MM-dd}");

    /// <summary>The own lab waits, and comes back after the exercise.</summary>
    public bool KeepsOwnLab => _ownJson is not null;

    /// <summary>The own lab of the user, also while the lab holds something else.</summary>
    public LabFile OwnLab => _ownJson is null ? LabFile.Of(Lab) : LabFile.Read(_ownJson).File!;

    /// <summary>The exercise whose lab the user prepares now, or null.</summary>
    public ExerciseDraft? Prepared { get; private set; }

    /// <summary>The start of the current exercise is known.</summary>
    public bool CanStartAgain => FindStart() is not null;

    /// <summary>The user has hidden the steps of the exercise. It counts for every page.</summary>
    public bool IsGuideHidden { get; set; }

    /// <summary>The part of the area that the map shows, as the user has set it.</summary>
    public MapView MapView { get; set; } = MapView.Default;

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
        RadioModels.All.FirstOrDefault(model => model.Name == modelName) is { } model ? Lab.NewRadioCodeplug(model).Json
        : RepeaterCodeplug.Sample.Json;

    /// <summary>Adds a device with a free name. It is on the map when there is room.</summary>
    /// <param name="json">Settings without problems, or null for the default ones.</param>
    public ILabStation AddDevice(string modelName, string? json = null)
    {
        if (RadioModels.All.FirstOrDefault(model => model.Name == modelName) is { } radio)
        {
            return Lab.AddNewRadio(radio, json is null ? null : Codeplug.Read(json, radio).Codeplug);
        }
        return Lab.AddNewRepeater(_texts["RepeaterNumber"], json is null ? null : RepeaterCodeplug.Read(json, RepeaterModel.Slr5500).Codeplug);
    }

    /// <summary>A file name that every system accepts.</summary>
    /// <param name="ending">Stays at the end of the name, also when the title is too long.</param>
    public static string FileNameOf(string title, string ending = "")
    {
        var name = string.Concat(title.Select(sign => char.IsControl(sign) || "<>:\"/\\|?*".Contains(sign) ? '-' : sign)).Trim(' ', '.');
        return (name.Length > 80 ? name[..80] : name) + ending + LabFile.Extension;
    }

    /// <summary>The lab of a new exercise: three radios with default settings.</summary>
    public LabFile NewLab()
    {
        using var lab = new Lab(_clock);
        foreach (var name in FirstModels)
        {
            lab.AddNewRadio(RadioModels.All.First(model => model.Name == name));
        }
        return LabFile.Of(lab);
    }

    /// <summary>Starts an exercise in place of the current one. Own devices wait until its end.</summary>
    /// <param name="file">A lab file with an exercise. It can already have results.</param>
    public void Start(LabFile file)
    {
        FinishPreparing();
        if (Lab.Exercise is null)
        {
            _ownJson = CurrentJson;
        }
        // The devices of a result aren't as they were at the start.
        _startJson = file.Exercise!.HasResults ? null : file.ToJson();
        IsGuideHidden = false;
        Lab.Open(file);
        _backgroundSave.Start();
    }

    public void StartAgain()
    {
        if (FindStart() is { } file)
        {
            Lab.Open(file);
        }
    }

    /// <summary>Ends the exercise. The own devices come back. Without them, those of the exercise stay.</summary>
    public void EndExercise()
    {
        if (_ownJson is null)
        {
            Lab.EndExercise();
        }
        else
        {
            RestoreOwnLab();
        }
        _startJson = null;
        _backgroundSave.Start();
    }

    /// <summary>Opens a lab file. An exercise starts, and another lab replaces the own one.</summary>
    public void Open(LabFile file)
    {
        if (file.Exercise is not null)
        {
            Start(file);
            return;
        }
        if (Prepared is null)
        {
            (_ownJson, _startJson) = (null, null);
            _backgroundSave.Start();
        }
        Lab.Open(file);
    }

    /// <summary>Puts the start of an exercise into the lab, so that the user can change it there.</summary>
    public void Prepare(ExerciseDraft draft)
    {
        FinishPreparing();
        if (Lab.Exercise is null)
        {
            _ownJson = CurrentJson;
        }
        _startJson = null;
        Prepared = draft;
        Lab.Open(draft.Lab);
        _backgroundSave.Start();
    }

    /// <summary>Takes the devices from the lab into the exercise that the user prepares. The own lab comes back.</summary>
    public void FinishPreparing()
    {
        if (Prepared is null)
        {
            return;
        }
        Prepared.Lab = LabFile.Of(Lab);
        _library.Save();
        Prepared = null;
        RestoreOwnLab();
        _backgroundSave.Start();
    }

    private void RestoreOwnLab()
    {
        var own = OwnLab;
        _ownJson = null;
        Lab.Open(own);
    }

    /// <summary>The start that was kept, or that of the exercise with the same ID.</summary>
    private LabFile? FindStart() => Lab.Exercise is not { } exercise ? null
        : _startJson is not null ? LabFile.Read(_startJson).File
        : SampleExercises.Find(exercise.Id) ?? _library.Find(exercise.Id)?.ToFile();

    private string ToBackgroundText() => new JsonObject
    {
        ["own"] = _ownJson,
        ["start"] = _startJson,
        ["prepared"] = Prepared?.Id,
    }.ToJsonString();

    /// <summary>Finds what waits behind the saved lab. It counts only together with an exercise or its preparation.</summary>
    private async Task LoadBackgroundAsync()
    {
        if (await _backgroundSave.LoadAsync() is not { } text || JsonNode.Parse(text) is not JsonObject saved)
        {
            return;
        }
        Prepared = Lab.Exercise is null ? _library.Find((string?)saved["prepared"]) : null;
        if (Prepared is null && Lab.Exercise is null && (string?)saved["prepared"] is null)
        {
            return;
        }
        // A newer version can have saved a lab that this one can't open.
        _ownJson = (string?)saved["own"] is { } own && LabFile.Read(own).File is not null ? own : null;
        _startJson = Lab.Exercise is not null && (string?)saved["start"] is { } start && LabFile.Read(start).File is not null ? start : null;
        if (Prepared is null && Lab.Exercise is null && _ownJson is not null)
        {
            // The exercise has been deleted while its lab was open.
            RestoreOwnLab();
        }
    }

    private async Task LoadOnceAsync()
    {
        await _library.LoadAsync();
        var json = await _autoSave.LoadAsync();
        if (json is not null && LabFile.Read(json).File is { } file)
        {
            Lab.Open(file);
            RemovedDevices = file.RemovedDevices;
            await LoadBackgroundAsync();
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
