using System.Globalization;
using RadioSimulator.Engine;

namespace RadioSimulator.Ui.Layout;

/// <summary>The project's addresses on GitHub.</summary>
public static class ProjectLinks
{
    public const string Repository = "https://github.com/vahoist/radiosimulators";

    public static string Commit(string hash) => $"{Repository}/commit/{hash}";

    // The forms are in .github/ISSUE_TEMPLATE, one per interface language. GitHub fills in a field of the form from its ID in the address.
    public static string ReportMistake(CultureInfo language) =>
        $"{NewIssue("report-mistake", language)}&version={Uri.EscapeDataString(BuildInfo.Current.Version)}";

    public static string SuggestImprovement(CultureInfo language) => NewIssue("suggest-improvement", language);

    private static string NewIssue(string form, CultureInfo language) =>
        $"{Repository}/issues/new?template={form}.{language.Name}.yml";
}
