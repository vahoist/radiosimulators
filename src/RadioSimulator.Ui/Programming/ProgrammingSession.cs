using System.Text.Json.Nodes;
using RadioSimulator.Engine.BaseStations;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Programming;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;
using RadioSimulator.Ui.Files;
using RadioSimulator.Ui.Labs;

namespace RadioSimulator.Ui.Programming;

/// <summary>
/// The settings that are open in the programming window. They are a copy: a device gets them only when the user writes them.
/// The steps follow the CPS help, MN006055A01-AB, 1.1.1.2.1–1.1.1.2.4.
/// </summary>
public sealed class ProgrammingSession
{
    private readonly LabSession _labs;
    private readonly AutoSave _autoSave;
    private Task? _loading;
    private string _cleanJson = "";

    public ProgrammingSession(LabSession labs, FileStore files, TimeProvider clock)
    {
        _labs = labs;
        _autoSave = new(files, clock, "programming", ToSavedText);
    }

    /// <summary>The names of all models that can be programmed.</summary>
    public static IReadOnlyList<string> Models { get; } =
        [.. RadioModels.All.Select(model => model.Name), .. RepeaterModel.All.Select(model => model.Name), BaseStationCodeplug.ModelName];

    /// <summary>Null when nothing is open.</summary>
    public SettingsEditor? Editor { get; private set; }

    /// <summary>The model that the settings are for.</summary>
    public string ModelName { get; private set; } = Models[0];

    /// <summary>The device that the settings were read from, or null when they come from a file or are new.</summary>
    public ILabStation? Source { get; private set; }

    /// <summary>The name of the opened file, or null.</summary>
    public string? FileName { get; private set; }

    /// <summary>The path of the item that the user looks at.</summary>
    public string Selected
    {
        get;
        set
        {
            field = value;
            if (Editor is not null)
            {
                _autoSave.Start();
            }
        }
    } = "general";

    /// <summary>The device that another page asked to program, or null.</summary>
    public ILabStation? Wanted { get; set; }

    /// <summary>The model of a new device that another page asked to program, or null.</summary>
    public string? WantedModel { get; set; }

    /// <summary>The settings are for a new device. It joins the lab when they are written.</summary>
    public bool IsNewDevice { get; private set; }

    public IReadOnlyList<ConfigurationProblem> Problems { get; private set; } = [];

    /// <summary>The settings without problems, or null. Only for a radio.</summary>
    public Codeplug? Codeplug { get; private set; }

    public bool HasChanges => Editor is not null && (IsNewDevice || Editor.ToJson() != _cleanJson);

    public RadioModel? RadioModel => RadioModels.All.FirstOrDefault(model => model.Name == ModelName);

    /// <summary>Opens the settings of the last visit. Only the first call does something.</summary>
    public Task LoadAsync() => _loading ??= LoadOnceAsync();

    /// <summary>A cable reaches only a device that is switched on. One that isn't on the map can always be programmed.</summary>
    public static bool IsReachable(ILabStation station) => !station.IsOnMap || station switch
    {
        LabRadio radio => radio.Radio.State is not (RadioState.Off or RadioState.StartingUp),
        LabRepeater repeater => repeater.Repeater.IsReady,
        LabBaseStation baseStation => baseStation.Station.IsReady,
        _ => false,
    };

    public static string ModelOf(ILabStation station) => station switch
    {
        LabRadio radio => radio.Radio.Model.Name,
        LabRepeater repeater => repeater.Repeater.Model.Name,
        LabBaseStation => BaseStationCodeplug.ModelName,
        _ => "",
    };

    public void Read(ILabStation station)
    {
        var json = station switch
        {
            LabRadio radio => radio.Codeplug.Json,
            LabRepeater repeater => repeater.Codeplug.Json,
            LabBaseStation baseStation => baseStation.Codeplug.Json,
            _ => throw new ArgumentException("The device has no settings.", nameof(station)),
        };
        Open(json, ModelOf(station));
        Source = station;
    }

    public void CreateNew(string modelName) => Open(FormOf(modelName).EmptyJson, modelName);

    /// <summary>Opens the default settings of a new device.</summary>
    public void CreateDevice(string modelName)
    {
        Open(_labs.DefaultSettingsOf(modelName), modelName);
        IsNewDevice = true;
    }

    /// <returns>What is wrong with the file, or nothing when it is open now.</returns>
    public IReadOnlyList<ConfigurationProblem> OpenFile(string name, string json)
    {
        // The file doesn't name its model. It is probably for the same one as before, and the user can change it.
        var checks = Models.OrderBy(model => model != ModelName).Select(model => (Model: model, Check(json, model).Problems)).ToList();
        var (modelName, problems) = checks.MinBy(check => check.Problems.Count);
        if (problems.Count == 0)
        {
            Open(json, modelName);
            FileName = name;
        }
        return problems;
    }

    /// <summary>Checks the settings for another radio model. A device keeps its own.</summary>
    public void ChangeModel(string modelName)
    {
        ModelName = modelName;
        if (FormOf(modelName) is var form && form != Editor!.Form)
        {
            // Another maker has other names for the same settings.
            Editor = new(form, Editor.ToJson());
        }
        Check();
    }

    /// <summary>Tells that the settings are saved as a file.</summary>
    public void MarkSaved()
    {
        _cleanJson = Editor!.ToJson();
        _autoSave.Start();
    }

    /// <summary>Call this after every change of the settings.</summary>
    public void Check()
    {
        (Codeplug, Problems) = Check(Editor!.ToJson(), ModelName);
        _autoSave.Start();
    }

    /// <summary>Writes the settings back to the device that they were read from, which restarts, or adds the new device to the lab.</summary>
    public void Write()
    {
        var json = Editor!.ToJson();
        if (IsNewDevice)
        {
            Source = _labs.AddDevice(ModelName, json);
            _labs.Selected = Source;
            IsNewDevice = false;
        }
        else if (Source is LabRadio radio)
        {
            _labs.Lab.Program(radio, Codeplug!);
        }
        else if (Source is LabRepeater repeater)
        {
            _labs.Lab.Program(repeater, RepeaterCodeplug.Read(json, repeater.Repeater.Model).Codeplug!);
        }
        else if (Source is LabBaseStation baseStation)
        {
            _labs.Lab.Program(baseStation, BaseStationCodeplug.Read(json).Codeplug!);
        }
        MarkSaved();
    }

    /// <summary>The radios that can get a copy of the settings.</summary>
    public IReadOnlyList<LabRadio> CloneTargets =>
        [.. _labs.Lab.Devices.OfType<LabRadio>().Where(radio => radio != Source && radio.Radio.Model.Name == ModelName)];

    /// <summary>Copies the settings to another radio, which gets its own ID and alias.</summary>
    /// <returns>What is wrong with the ID or alias. Then nothing is written.</returns>
    public IReadOnlyList<ConfigurationProblem> Clone(LabRadio target, int radioId, string alias)
    {
        var (codeplug, problems) = Codeplug.Read(Codeplug.WithIdentity(Editor!.ToJson(), radioId, alias), target.Radio.Model);
        if (codeplug is not null)
        {
            _labs.Lab.Program(target, codeplug);
        }
        return problems;
    }

    private static SettingsForm FormOf(string modelName) =>
        RadioModels.All.FirstOrDefault(model => model.Name == modelName) is { } model ? SettingsForm.Of(model)
        : modelName == BaseStationCodeplug.ModelName ? SettingsForm.BaseStation
        : SettingsForm.Repeater;

    private static (Codeplug? Codeplug, IReadOnlyList<ConfigurationProblem> Problems) Check(string json, string modelName) =>
        RadioModels.All.FirstOrDefault(model => model.Name == modelName) is { } model
            ? Engine.Models.Codeplug.Read(json, model)
            : modelName == BaseStationCodeplug.ModelName ? (null, BaseStationCodeplug.Read(json).Problems)
            : (null, RepeaterCodeplug.Read(json, RepeaterModel.All.Single(model => model.Name == modelName)).Problems);

    private void Open(string json, string modelName)
    {
        Editor = new(FormOf(modelName), json);
        ModelName = modelName;
        Source = null;
        IsNewDevice = false;
        FileName = null;
        Selected = "general";
        _cleanJson = Editor.ToJson();
        Check();
    }

    private async Task LoadOnceAsync()
    {
        await _labs.LoadAsync();
        if (await _autoSave.LoadAsync() is { } text && JsonNode.Parse(text) is JsonObject saved
            && (string?)saved["model"] is { } savedName && RadioModels.CurrentName(savedName) is var modelName && Models.Contains(modelName))
        {
            Open(saved["settings"]!.ToJsonString(), modelName);
            _cleanJson = new SettingsEditor(Editor!.Form, saved["clean"]!.ToJsonString()).ToJson();
            FileName = (string?)saved["fileName"];
            Selected = (string)saved["selected"]!;
            IsNewDevice = (bool?)saved["newDevice"] ?? false;
            Source = saved["source"] is { } index ? _labs.Lab.Devices.ElementAtOrDefault((int)index) : null;
            Source = Source is not null && ModelOf(Source) == modelName ? Source : null;
        }
        // The place of the source in the lab can change, and it belongs to the saved text.
        _labs.Lab.Changed += () =>
        {
            if (Source is not null)
            {
                Source = _labs.Lab.Devices.Contains(Source) ? Source : null;
                _autoSave.Start();
            }
        };
    }

    private string ToSavedText() => new JsonObject
    {
        ["model"] = ModelName,
        ["fileName"] = FileName,
        ["selected"] = Selected,
        ["newDevice"] = IsNewDevice,
        ["source"] = Source is null ? null : _labs.Lab.Devices.ToList().IndexOf(Source),
        ["settings"] = JsonNode.Parse(Editor!.ToJson()),
        ["clean"] = JsonNode.Parse(_cleanJson),
    }.ToJsonString();
}
