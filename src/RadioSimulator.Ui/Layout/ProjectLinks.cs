using System.Globalization;

namespace RadioSimulator.Ui.Layout;

/// <summary>The project's addresses on GitHub.</summary>
public static class ProjectLinks
{
    public const string Repository = "https://github.com/vahoist/radiosimulators";

    // The forms are in .github/ISSUE_TEMPLATE, one per interface language.
    public static string ReportMistake(CultureInfo language) => NewIssue("report-mistake", language);

    public static string SuggestImprovement(CultureInfo language) => NewIssue("suggest-improvement", language);

    private static string NewIssue(string form, CultureInfo language) =>
        $"{Repository}/issues/new?template={form}.{language.Name}.yml";
}
