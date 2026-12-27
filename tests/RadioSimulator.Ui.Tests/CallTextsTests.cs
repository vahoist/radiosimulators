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
        Assert.All(misses, miss => Assert.Contains("Repeater 1", TestTexts.Localizer.Explain(new(repeater, miss, null, 1, 2))));
        Assert.NotEmpty(TestTexts.Localizer.Explain(null));
        lab.Dispose();
    }

    private static void AssertTexts(Reception reception)
    {
        Assert.NotEmpty(TestTexts.Localizer.Result(reception));
        Assert.NotEmpty(TestTexts.Localizer.Reason(reception));
        Assert.NotEmpty(TestTexts.Localizer.Explanation(reception));
    }
}
