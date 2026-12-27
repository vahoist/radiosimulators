using Microsoft.Extensions.Time.Testing;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>A radio with a sample configuration and a clock that the test moves.</summary>
internal sealed class TestRadio
{
    public const int AnalogueChannel = 5;

    /// <summary>A DP4400e with the first sample.</summary>
    /// <param name="changes">Fields to change in the sample, as path and JSON value. Null removes the field.</param>
    public TestRadio(params (string Path, string? Value)[] changes)
        : this("DP4400e", "student-1.json", changes)
    {
    }

    public TestRadio(string model, string sample, params (string Path, string? Value)[] changes)
    {
        var json = changes.Aggregate(
            SampleConfigurations.Read(sample),
            (json, change) => JsonEditor.Change(json, change.Path, change.Value));
        var result = ConfigurationReader.Read(json);
        Assert.Empty(result.Problems);
        Radio = new Radio(ModelOf(model), result.Configuration!, Clock);
    }

    public static RadioModel ModelOf(string name) => RadioModels.All.Single(model => model.Name == name);

    public FakeTimeProvider Clock { get; } = new();

    public Radio Radio { get; }

    public static Radio Started(params (string Path, string? Value)[] changes) => new TestRadio(changes).Start();

    public Radio Start()
    {
        Radio.TurnVolumeKnob(5);
        Clock.Advance(Radio.StartUpTime);
        return Radio;
    }
}
