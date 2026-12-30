using System.Runtime.CompilerServices;
using RadioSimulator.Engine.Models;
using RadioSimulator.Ui.Layout;
using RadioSimulator.Ui.Localization;

namespace RadioSimulator.Ui.Tests;

public class ProjectLinksTests
{
    public static TheoryData<string> Languages => new(InterfaceLanguages.All.Select(language => language.Name));

    [Theory]
    [MemberData(nameof(Languages))]
    public void The_mistake_form_exists_and_lists_every_radio(string language)
    {
        var lines = File.ReadLines(FormOf(ProjectLinks.ReportMistake(new(language)))).Select(line => line.Trim()).ToList();

        Assert.All(RadioModels.All, model => Assert.Contains($"- {model.Name}", lines));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void The_improvement_form_exists(string language) =>
        Assert.True(File.Exists(FormOf(ProjectLinks.SuggestImprovement(new(language)))));

    [Fact]
    public void The_mistake_link_opens_the_form_of_the_language() =>
        Assert.Equal(
            "https://github.com/vahoist/radiosimulators/issues/new?template=report-mistake.uk.yml",
            ProjectLinks.ReportMistake(new("uk")));

    private static string FormOf(string link, [CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", ".github", "ISSUE_TEMPLATE", link.Split("template=")[1]);
}
