using RadioSimulator.Engine.Programming;
using RadioSimulator.Ui.Localization;
using RadioSimulator.Ui.Programming;

namespace RadioSimulator.Ui.Tests;

public class HelpTextsTests
{
    [Fact]
    public void Every_field_has_help_in_every_language_and_there_is_no_other_help()
    {
        var fields = from form in new[] { SettingsForm.Radio, SettingsForm.HyteraRadio, SettingsForm.TetraRadio, SettingsForm.Repeater, SettingsForm.BaseStation }
                     from set in form.Sets
                     from field in set.Fields
                     select (form, set, field);

        Assert.All(fields, item => Assert.All(InterfaceLanguages.All, language =>
            Assert.NotEmpty(HelpTexts.Of(item.form, item.set, item.field, language))));
        Assert.Equal(fields.Select(item => HelpTexts.KeyOf(item.form, item.set, item.field)).Distinct().Order(), HelpTexts.Keys.Order());
    }
}
