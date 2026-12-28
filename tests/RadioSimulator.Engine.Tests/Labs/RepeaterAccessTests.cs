using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Models;
using RadioSimulator.Engine.Radios;
using RadioSimulator.Engine.Repeaters;

namespace RadioSimulator.Engine.Tests.Labs;

/// <summary>Restricted Access to System, RAS. The sections are from the CPS help, MN006055A01-AB.</summary>
public class RepeaterAccessTests
{
    private const string Channel = TestLab.RepeaterChannel;
    private const string OwnKey = """{ "keys": [{ "name": "Key", "value": "school-1" }] }""";
    private const string OtherKey = """{ "keys": [{ "name": "Key", "value": "other-1" }] }""";

    private readonly TestLab _lab = new();

    [Theory, Trait("Section", "2.10.5.1")]
    [InlineData("disabled", null, null)]
    [InlineData("disabled", OwnKey, AccessProblem.KeyNotExpected)]
    [InlineData("enabled", null, AccessProblem.KeyMissing)]
    [InlineData("enabled", OwnKey, null)]
    [InlineData("enabled", OtherKey, AccessProblem.WrongKey)]
    [InlineData("migration", null, null)]
    [InlineData("migration", OwnKey, null)]
    [InlineData("migration", OtherKey, AccessProblem.WrongKey)]
    public void The_repeater_checks_the_key(string authentication, string? keys, AccessProblem? expected)
    {
        AddRepeater(authentication == "disabled" ? "{}" : $$"""{ "authentication": "{{authentication}}", "rasKey": "school-1" }""");
        AssertAccess(AddRadio(1, keys), expected);
    }

    [Theory, Trait("Section", "2.10.5.8-13")]
    [InlineData(5, null)]
    [InlineData(7, AccessProblem.RadioIdNotAllowed)]
    [InlineData(11, AccessProblem.RadioIdNotAllowed)]
    public void The_repeater_checks_the_radio_id(int radioId, AccessProblem? expected)
    {
        AddRepeater("""
            { "authentication": "enabled", "rasKey": "school-1", "radioIdRangeCheck": true, "radioIdRanges": [
              { "name": "Class", "min": 1, "max": 10 }, { "name": "Lost radio", "min": 7, "max": 7, "allow": false }] }
            """);
        AssertAccess(AddRadio(radioId, OwnKey), expected);
    }

    [Fact]
    public void Only_blocked_ranges_let_all_others_in()
    {
        var access = new RepeaterAccess(RasAuthentication.Migration, "000000", [new("Lost radio", 7, 7, false)]);

        Assert.Null(access.Check(null, 8));
        Assert.Equal(AccessProblem.RadioIdNotAllowed, access.Check(null, 7));
    }

    [Fact]
    public void A_direct_call_needs_no_key()
    {
        AddRepeater("""{ "authentication": "enabled", "rasKey": "school-1" }""");
        var (caller, receiver) = (_lab.Add(1), _lab.Add(2));

        caller.Talk();

        Assert.True(receiver.LastResult!.Reception.IsHeard);
    }

    [Fact]
    public void The_expected_result_uses_the_new_settings()
    {
        AddRepeater("""{ "authentication": "enabled", "rasKey": "school-1" }""");
        var radio = AddRadio(1, null);
        var codeplug = TestLab.Codeplug("DP4400e", "student-1.json", ("ras", OwnKey), (Channel + ".rasKey", "\"Key\""));

        Assert.Equal(RepeaterMiss.AccessRefused, _lab.Lab.CheckRepeater(radio)!.Miss);
        Assert.Null(_lab.Lab.ExpectRepeater(radio, codeplug.Configuration, codeplug.Configuration.Zones[1].Channels[0])!.Miss);
    }

    private void AssertAccess(LabRadio radio, AccessProblem? expected)
    {
        var receiver = AddRadio(99, null);

        radio.Talk();
        _lab.Clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(expected, _lab.Lab.CheckRepeater(radio)!.Access);
        Assert.Equal(expected is null ? null : TransmitBlock.NoRepeater, radio.Radio.TransmitBlock);
        // A key protects only the way to the repeater.
        Assert.Equal(expected is null, receiver.Radio.State == RadioState.Receiving);
    }

    private void AddRepeater(string security)
    {
        var (codeplug, problems) = RepeaterCodeplug.Read(JsonEditor.Change(RepeaterCodeplug.Sample.Json, "security", security), RepeaterModel.Slr5500);
        Assert.Empty(problems);
        _lab.Lab.AddRepeater("Repeater", new(0, 0), RepeaterModel.Slr5500, codeplug!, isOn: true);
        _lab.Clock.Advance(Repeater.StartUpTime);
    }

    private LabRadio AddRadio(int radioId, string? keys)
    {
        var radio = keys is null ? _lab.Add(radioId) : _lab.Add(radioId, 0, ("ras", keys), (Channel + ".rasKey", "\"Key\""));
        radio.Radio.SelectZone(1);
        return radio;
    }
}
