using RadioSimulator.Engine.Configuration;
using RadioSimulator.Ui.Configuration;

namespace RadioSimulator.Ui.Tests;

public class ProblemTextsTests
{
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_of_problem_has_an_explanation(ProblemKind kind) =>
        Assert.NotEmpty(TestTexts.Localizer.Describe(new ConfigurationProblem("path", kind, "a", "b", "c")));

    public static TheoryData<ProblemKind> Kinds => new(Enum.GetValues<ProblemKind>());

    [Fact]
    public void A_field_without_parts_asks_for_a_whole_number()
    {
        Assert.Equal("Use a whole number from 0 to 15.", TestTexts.Localizer.Describe(new("path", ProblemKind.NotInSteps, 0m, 15m, 1m)));
        Assert.Contains("steps of 500", TestTexts.Localizer.Describe(new("path", ProblemKind.NotInSteps, 0m, 7000m, 500m)));
    }
}
