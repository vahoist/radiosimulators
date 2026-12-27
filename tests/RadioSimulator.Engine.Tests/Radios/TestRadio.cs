using Microsoft.Extensions.Time.Testing;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;

namespace RadioSimulator.Engine.Tests.Radios;

/// <summary>A DP4400e with the first sample configuration and a clock that the test moves.</summary>
internal sealed class TestRadio
{
    public const int AnalogueChannel = 5;

    /// <param name="changes">Fields to change in the sample, as path and JSON value. Null removes the field.</param>
    public TestRadio(params (string Path, string? Value)[] changes)
    {
        var json = changes.Aggregate(
            SampleConfigurations.Read("student-1.json"),
            (json, change) => JsonEditor.Change(json, change.Path, change.Value));
        var result = ConfigurationReader.Read(json);
        Assert.Empty(result.Problems);
        Radio = new Radio(Dp4400e, result.Configuration!, Clock);
    }

    public static RadioModel Dp4400e => RadioModels.All.Single(model => model.Name == "DP4400e");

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
