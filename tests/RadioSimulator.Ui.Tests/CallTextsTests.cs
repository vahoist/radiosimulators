using RadioSimulator.Engine.Air;
using RadioSimulator.Engine.Labs;
using RadioSimulator.Ui.Labs;

namespace RadioSimulator.Ui.Tests;

public class CallTextsTests
{
    [Theory]
    [MemberData(nameof(Reasons))]
    public void Every_miss_has_a_reason_and_an_explanation(MissReason miss) =>
        AssertTexts(new(miss, null, Sent: 1, Expected: 2));

    [Theory]
    [InlineData(Quality.Good, false)]
    [InlineData(Quality.Moderate, false)]
    [InlineData(Quality.Bad, false)]
    [InlineData(Quality.Bad, true)]
    public void Every_quality_has_a_reason_and_an_explanation(Quality quality, bool isScrambled) =>
        AssertTexts(new(null, quality) { IsScrambled = isScrambled });

    public static TheoryData<MissReason> Reasons => new(Enum.GetValues<MissReason>());

    [Fact]
    public void Every_repeater_problem_has_an_explanation()
    {
        var lab = new Lab(TimeProvider.System);
        var repeater = lab.AddNewRepeater("Repeater {0}");

        RepeaterMiss?[] misses = [null, .. Enum.GetValues<RepeaterMiss>()];
        Assert.All(misses, miss => Assert.Contains("Repeater 1", TestTexts.Localizer.Explain(new RepeaterCheck(repeater, miss, null, 1, 2))));
        Assert.NotEmpty(TestTexts.Localizer.Explain((RepeaterCheck?)null));
        lab.Dispose();
    }

    [Fact]
    public void Every_base_station_problem_has_an_explanation()
    {
        using var lab = new Lab(TimeProvider.System);
        var station = lab.AddNewBaseStation("Base {0}");

        BaseStationMiss?[] misses = [null, .. Enum.GetValues<BaseStationMiss>()];
        Assert.All(misses, miss => Assert.Contains("Base 1", TestTexts.Localizer.Explain(new BaseStationCheck(station, miss, null, "1-1", "1-2"))));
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
