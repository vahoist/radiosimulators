using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Engine.Tests.Configuration;

public class ConfigurationReaderTests
{
    private const string FirstChannel = "zones[0].channels[0]";

    [Fact]
    public void Both_samples_load_and_can_call_each_other()
    {
        var first = Load("student-1.json");
        var second = Load("student-2.json");

        var (one, two) = (first.Zones[0].Channels[0], second.Zones[0].Channels[0]);
        Assert.Equal(one.TxFrequencyMhz, two.RxFrequencyMhz);
        Assert.Equal(one.RxFrequencyMhz, two.TxFrequencyMhz);
        Assert.Equal(one.Digital!.ColorCode, two.Digital!.ColorCode);
        Assert.Equal(CallIdOf(first, one), CallIdOf(second, two));
        Assert.NotEqual(first.General.RadioId, second.General.RadioId);

        static int CallIdOf(RadioConfiguration configuration, Channel channel) =>
            configuration.Contacts.Single(contact => contact.Name == channel.Digital!.Contact).CallId;
    }

    [Theory]
    [InlineData("general.radioId", "0", ProblemKind.OutOfRange, 1, 16776415)]
    [InlineData("general.radioId", "1.5", ProblemKind.NotInSteps, 1, 16776415, 1)]
    [InlineData("general.radioId", "\"1\"", ProblemKind.NumberExpected)]
    [InlineData("general.radioAlias", "\"A name that is too long\"", ProblemKind.TooLong, 16)]
    [InlineData("general.radioAlias", "\"\"", ProblemKind.Missing)]
    [InlineData("general.radioAlias", "5", ProblemKind.TextExpected)]
    [InlineData("general.language", "\"de\"", ProblemKind.NotAllowed, "en, ru, uk")]
    [InlineData("general.password", "\"12a4\"", ProblemKind.FourDigitsExpected)]
    [InlineData("general.allTones", "\"yes\"", ProblemKind.YesOrNoExpected)]
    [InlineData("general.colour", "1", ProblemKind.UnknownField)]
    [InlineData("general", "[]", ProblemKind.ObjectExpected)]
    [InlineData("buttons.longPressMs", "1100", ProblemKind.NotInSteps, 1000, 3750, 250)]
    [InlineData("buttons.emergencyShortPressMs", "800", ProblemKind.OutOfRange, 50, 750)]
    [InlineData("menu.hangTimeSeconds", "7", ProblemKind.NotAllowed, "5, 10, 15, 20, 25, 30, 60, 120")]
    [InlineData("contacts", "{}", ProblemKind.ListExpected)]
    [InlineData("contacts[2].callId", "5", ProblemKind.OutOfRange, 16777215, 16777215)]
    [InlineData("zones[1].name", "\"Direct\"", ProblemKind.Duplicate, "Direct")]
    [InlineData("rxGroupLists[0].contacts[0]", "\"Nobody\"", ProblemKind.NotFound, "Nobody")]
    [InlineData("rxGroupLists[0].contacts[0]", "\"Everyone\"", ProblemKind.GroupCallExpected, "Everyone")]
    [InlineData("scanLists[0].channels[0].channel", "\"Nowhere\"", ProblemKind.NotFound, "Nowhere")]
    [InlineData(FirstChannel + ".colorCode", "16", ProblemKind.OutOfRange, 0, 15)]
    [InlineData(FirstChannel + ".timeSlot", "3", ProblemKind.OutOfRange, 1, 2)]
    [InlineData(FirstChannel + ".contact", "\"Nobody\"", ProblemKind.NotFound, "Nobody")]
    [InlineData(FirstChannel + ".rxFrequencyMhz", "900", ProblemKind.OutOfRange, 136, 527)]
    [InlineData(FirstChannel + ".timeOutTimerSeconds", "50", ProblemKind.NotInSteps, 15, 495, 15)]
    [InlineData(FirstChannel + ".timeOutTimerSeconds", "\"infinite\"", ProblemKind.AnalogOnly)]
    [InlineData(FirstChannel + ".allowTalkaround", "true", ProblemKind.TalkaroundNeedsTwoFrequencies)]
    [InlineData(FirstChannel + ".squelch", "\"tight\"", ProblemKind.AnalogOnly)]
    [InlineData(FirstChannel + ".admitCriteria", "\"correctPl\"", ProblemKind.AnalogOnly)]
    [InlineData("zones[0].channels[4].colorCode", "1", ProblemKind.DigitalOnly)]
    [InlineData("zones[0].channels[4].admitCriteria", "\"colorCodeFree\"", ProblemKind.DigitalOnly)]
    [InlineData("zones[0].channels[4].bandwidthKhz", "15", ProblemKind.NotAllowed, "12.5, 20, 25")]
    [InlineData("zones[1].channels[1].allowTalkaround", "true", ProblemKind.NotOnReceiveOnly)]
    [InlineData("general.groupCallHangTimeMs", "7500", ProblemKind.OutOfRange, 0, 7000)]
    [InlineData("privacy.basicKey", "7", ProblemKind.BasicPrivacyOnly)]
    [InlineData("privacy.keys", "[]", ProblemKind.EnhancedPrivacyOnly)]
    [InlineData(FirstChannel + ".privacy", "true", ProblemKind.PrivacyTypeNeeded)]
    [InlineData(FirstChannel + ".privacyKey", "\"Key\"", ProblemKind.EnhancedPrivacyOnly)]
    [InlineData(FirstChannel + ".inCallCriteria", "\"never\"", ProblemKind.NotAllowed, "always, followAdmitCriteria")]
    [InlineData("zones[0].channels[4].rxDpl", "\"089\"", ProblemKind.OctalCodeExpected)]
    [InlineData("formatVersion", "2", ProblemKind.UnsupportedVersion, 1)]
    public void A_wrong_value_gives_one_problem_at_its_place(
        string path, string value, ProblemKind kind, params object[] details)
    {
        var result = ConfigurationReader.Read(Change("student-1.json", path, value));

        Assert.Null(result.Configuration);
        var problem = Assert.Single(result.Problems);
        Assert.Equal((path, kind), (problem.Path, problem.Kind));
        Assert.Equal(details.Select(AsText), problem.Details.Select(AsText));

        static string? AsText(object detail) => Convert.ToString(detail, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void Missing_required_fields_are_all_reported()
    {
        var result = ConfigurationReader.Read("""{ "formatVersion": 1 }""");

        Assert.Equal(
            ["general.radioId", "general.radioAlias", "zones"],
            result.Problems.Select(problem => problem.Path));
        Assert.Equal([ProblemKind.Missing, ProblemKind.Missing, ProblemKind.NoChannels], result.Problems.Select(problem => problem.Kind));
    }

    [Theory]
    [InlineData("""{ "type": "basic" }""", "privacy.basicKey", ProblemKind.Missing)]
    [InlineData("""{ "type": "enhanced" }""", "privacy.keys", ProblemKind.NoKeys)]
    [InlineData("""{ "type": "enhanced", "keys": [{ "id": 1, "name": "A", "value": "XY" }] }""", "privacy.keys[0].value", ProblemKind.HexKeyExpected)]
    [InlineData("""{ "type": "enhanced", "keys": [{ "id": 1, "name": "A", "value": "000" }] }""", "privacy.keys[0].value", ProblemKind.HexKeyExpected)]
    [InlineData("""{ "type": "enhanced", "keys": [{ "id": 1, "name": "A", "value": "FFFFFFFFFF" }] }""", "privacy.keys[0].value", ProblemKind.HexKeyExpected)]
    [InlineData("""{ "type": "enhanced", "keys": [{ "id": 1, "name": "A", "value": "1" }, { "id": 1, "name": "B", "value": "2" }] }""", "privacy.keys[1].id", ProblemKind.Duplicate)]
    [InlineData("""{ "type": "basic", "basicKey": 1, "symmetricKeys": [{ "id": 1, "name": "A", "value": "1" }] }""", "privacy.symmetricKeys", ProblemKind.OnePrivacyOnly)]
    [InlineData("""{ "symmetricKeys": [{ "id": 1, "name": "A", "value": "XY" }] }""", "privacy.symmetricKeys[0].value", ProblemKind.LongHexKeyExpected)]
    [InlineData("""{ "symmetricKeys": [{ "id": 1, "name": "A", "value": "1" }, { "id": 2, "name": "A", "value": "2" }] }""", "privacy.symmetricKeys[1].name", ProblemKind.Duplicate)]
    public void Privacy_needs_correct_keys(string privacy, string path, ProblemKind kind)
    {
        var problem = Assert.Single(ConfigurationReader.Read(Change("student-1.json", "privacy", privacy)).Problems);

        Assert.Equal((path, kind), (problem.Path, problem.Kind));
    }

    [Fact]
    public void A_channel_with_enhanced_privacy_needs_a_known_key()
    {
        var json = JsonEditor.Change(
            Change("student-1.json", "privacy", """{ "type": "enhanced", "keys": [{ "id": 1, "name": "Key", "value": "1" }] }"""),
            FirstChannel + ".privacy", "true");

        Assert.Equal(
            new(FirstChannel + ".privacyKey", ProblemKind.Missing), Assert.Single(ConfigurationReader.Read(json).Problems));
        var problem = Assert.Single(
            ConfigurationReader.Read(JsonEditor.Change(json, FirstChannel + ".privacyKey", "\"Other\"")).Problems);
        Assert.Equal((FirstChannel + ".privacyKey", ProblemKind.NotFound), (problem.Path, problem.Kind));
    }

    [Theory]
    [InlineData("privacy", """{ "symmetricKeys": [{ "id": 1, "name": "Key", "value": "1" }] }""", ".symmetricKey", ProblemKind.NotFound)]
    [InlineData("privacy", """{ "type": "basic", "basicKey": 1 }""", ".symmetricKey", ProblemKind.OnePrivacyOnly)]
    [InlineData("ras", """{ "keys": [{ "name": "Key", "value": "000000" }] }""", ".rasKey", ProblemKind.NotFound)]
    public void A_channel_needs_a_known_symmetric_and_ras_key(string section, string value, string field, ProblemKind kind)
    {
        var json = JsonEditor.Change(Change("student-1.json", section, value), FirstChannel + field, "\"Other\"");

        var problem = Assert.Single(ConfigurationReader.Read(json).Problems);
        Assert.Equal((FirstChannel + field, kind), (problem.Path, problem.Kind));
    }

    [Fact]
    public void A_ras_key_has_enough_characters() => Assert.Equal(
        ProblemKind.RasKeyExpected,
        Assert.Single(ConfigurationReader.Read(Change("student-1.json", "ras", """{ "keys": [{ "name": "Key", "value": "12345" }] }""")).Problems).Kind);

    [Fact]
    public void A_channel_has_a_tone_or_a_code_but_not_both()
    {
        const string Channel = "zones[0].channels[4]";
        var json = JsonEditor.Change(Change("student-1.json", Channel + ".rxTplHz", "100"), Channel + ".rxDpl", "\"023\"");

        Assert.Equal(new(Channel + ".rxDpl", ProblemKind.ToneOrCode), Assert.Single(ConfigurationReader.Read(json).Problems));
    }

    [Fact]
    public void Correct_pl_needs_a_receive_tone()
    {
        var result = ConfigurationReader.Read(
            Change("student-1.json", "zones[0].channels[4].admitCriteria", "\"correctPl\""));

        Assert.Equal(new("zones[0].channels[4].rxTplHz", ProblemKind.ToneOrCodeNeeded), Assert.Single(result.Problems));
    }

    [Fact]
    public void An_analogue_channel_can_have_no_time_out()
    {
        var result = ConfigurationReader.Read(
            Change("student-1.json", "zones[0].channels[4].timeOutTimerSeconds", "\"infinite\""));

        Assert.Null(result.Configuration!.Zones[0].Channels[4].TimeOutTimer);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("""{ "formatVersion": 1, "formatVersion": 1 }""")]
    public void A_file_that_is_not_json_is_rejected(string text) =>
        Assert.Equal(ProblemKind.NotJson, Assert.Single(ConfigurationReader.Read(text).Problems).Kind);

    private static RadioConfiguration Load(string sample)
    {
        var result = ConfigurationReader.Read(SampleConfigurations.Read(sample));
        Assert.Empty(result.Problems);
        return result.Configuration!;
    }

    private static string Change(string sample, string path, string value) =>
        JsonEditor.Change(SampleConfigurations.Read(sample), path, value);
}
