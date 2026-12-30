using System.Globalization;

namespace RadioSimulator.Ui.Layout;

/// <summary>The project's addresses on GitHub.</summary>
public static class ProjectLinks
{
    public const string Repository = "https://github.com/vahoist/radiosimulators";

    /// <summary>The form for a mistake, in the language of the interface. The forms are in .github/ISSUE_TEMPLATE.</summary>
    public static string ReportMistake(CultureInfo language) =>
        $"{Repository}/issues/new?template={ReportForm(language)}";

    public static string ReportForm(CultureInfo language) => $"report-mistake.{language.Name}.yml";
}
