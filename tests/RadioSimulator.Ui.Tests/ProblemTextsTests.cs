using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Ui.Configuration;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Tests;

public class ProblemTextsTests
{
    private static readonly IStringLocalizer<InterfaceTexts> Texts = new ServiceCollection()
        .AddLocalization()
        .AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>))
        .AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance)
        .BuildServiceProvider()
        .GetRequiredService<IStringLocalizer<InterfaceTexts>>();

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_of_problem_has_an_explanation(ProblemKind kind) =>
        Assert.NotEmpty(Texts.Describe(new ConfigurationProblem("path", kind, "a", "b", "c")));

    public static TheoryData<ProblemKind> Kinds => new(Enum.GetValues<ProblemKind>());
}
