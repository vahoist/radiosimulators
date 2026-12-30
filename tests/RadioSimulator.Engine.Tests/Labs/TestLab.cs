using Microsoft.Extensions.Time.Testing;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>A lab whose radios are already on, and a clock that the test moves.</summary>
internal sealed class TestLab
{
    public const string FirstChannel = "zones[0].channels[0]";
    public const string AnalogueChannel = "zones[0].channels[4]";
    public const string RepeaterChannel = "zones[1].channels[0]";
    public const int AnaloguePosition = 5;

    public TestLab() => Lab = new Lab(Clock);

    public FakeTimeProvider Clock { get; } = new();

    public Lab Lab { get; }

    /// <summary>Adds a DP4400e with the sample "student-1", which gets its own ID.</summary>
    public LabRadio Add(int radioId, double kilometres = 0, params (string Path, string? Value)[] changes) =>
        Add("DP4400e", "student-1.json", radioId, kilometres, changes);

    public LabRadio Add(
        string model, string sample, int radioId, double kilometres = 0, params (string Path, string? Value)[] changes)
    {
        var radio = Lab.AddRadio(
            new(kilometres, 0), ModelOf(model),
            Codeplug(model, sample, [("general.radioId", radioId.ToString()), ("general.radioAlias", $"\"Student {radioId}\""), .. changes]));
        radio.Radio.SwitchOn(5);
        Clock.Advance(Radio.StartUpTime);
        return radio;
    }

    public static Codeplug Codeplug(string model, string sample, params (string Path, string? Value)[] changes)
    {
        var (codeplug, problems) = Engine.Models.Codeplug.Read(
            changes.Aggregate(
                SampleConfigurations.Read(sample), (json, change) => JsonEditor.Change(json, change.Path, change.Value)),
            ModelOf(model));
        Assert.Empty(problems);
        return codeplug!;
    }

    public static RadioModel ModelOf(string name) => RadioModels.All.Single(model => model.Name == name);
}

internal static class LabRadioExtensions
{
    public static void Talk(this LabRadio radio) => radio.Radio.Press(ControlKind.Ptt);

    public static void StopTalking(this LabRadio radio) => radio.Radio.Release(ControlKind.Ptt);

    public static void Click(this LabRadio radio, ControlKind control)
    {
        radio.Radio.Press(control);
        radio.Radio.Release(control);
    }
}
