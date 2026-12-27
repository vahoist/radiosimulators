using RadioSimulator.Engine.Air;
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

    private static void AssertTexts(Reception reception)
    {
        Assert.NotEmpty(TestTexts.Localizer.Result(reception));
        Assert.NotEmpty(TestTexts.Localizer.Reason(reception));
        Assert.NotEmpty(TestTexts.Localizer.Explanation(reception));
    }
}
