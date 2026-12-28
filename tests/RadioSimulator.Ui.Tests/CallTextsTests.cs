using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Engine.Repeaters;
using RadioSimulator.Ui.Labs;

namespace RadioSimulator.Ui.Tests;

public class CallTextsTests
{
    [Theory]
    [MemberData(nameof(Reasons))]
    public void Every_miss_has_a_reason_and_an_explanation(MissReason miss) =>
        AssertTexts(new(miss, Sent: miss == MissReason.UnknownPrivacyKey ? new PrivacyKeyId(PrivacyKind.Symmetric, 1) : 1, Expected: 2));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_received_call_has_a_reason_and_an_explanation(bool isScrambled) =>
        AssertTexts(new(null) { IsScrambled = isScrambled });

    public static TheoryData<MissReason> Reasons => new(Enum.GetValues<MissReason>());

    [Fact]
    public void Every_repeater_problem_has_an_explanation()
    {
        var lab = new Lab(TimeProvider.System);
        var repeater = lab.AddNewRepeater("Repeater {0}");

        RepeaterMiss?[] misses = [null, .. Enum.GetValues<RepeaterMiss>()];
        Assert.All(misses, miss => Assert.Contains("Repeater 1", TestTexts.Localizer.Explain(new RepeaterCheck(repeater, miss, 1, 2))));
        var refusals = Enum.GetValues<AccessProblem>().Select(access =>
            TestTexts.Localizer.Explain(new RepeaterCheck(repeater, RepeaterMiss.AccessRefused, 1, Access: access))).ToList();
        Assert.Equal(refusals.Count, refusals.Distinct().Count());
        Assert.NotEmpty(TestTexts.Localizer.Explain((RepeaterCheck?)null));
        lab.Dispose();
    }

    [Fact]
    public void Every_base_station_problem_has_an_explanation()
    {
        using var lab = new Lab(TimeProvider.System);
        var station = lab.AddNewBaseStation("Base {0}");

        BaseStationMiss?[] misses = [null, .. Enum.GetValues<BaseStationMiss>()];
        Assert.All(misses, miss => Assert.Contains("Base 1", TestTexts.Localizer.Explain(new BaseStationCheck(station, miss, "1-1", "1-2"))));
        Assert.NotEmpty(TestTexts.Localizer.Explain((BaseStationCheck?)null));
    }

    private static void AssertTexts(Reception reception)
    {
        Assert.NotEmpty(TestTexts.Localizer.Result(reception));
        Assert.NotEmpty(TestTexts.Localizer.Reason(reception));
        Assert.NotEmpty(TestTexts.Localizer.Explanation(reception));
        Assert.NotEmpty(TestTexts.Localizer.OnMap(reception));
    }
}
