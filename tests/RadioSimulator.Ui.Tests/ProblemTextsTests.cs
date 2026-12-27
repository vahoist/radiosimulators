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
}
