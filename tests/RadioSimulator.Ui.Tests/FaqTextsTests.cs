using System.Globalization;
using System.Resources;
using RadioSimulator.Ui.Faq;
using RadioSimulator.Ui.Localization;
using RadioSimulator.Ui.Resources;

namespace RadioSimulator.Ui.Tests;

public class FaqTextsTests
{
    [Fact]
    public void Every_question_has_an_answer_in_every_language_with_names_that_exist()
    {
        var texts = new ResourceManager(typeof(InterfaceTexts));
        var languages = InterfaceLanguages.All.Select(language => language.TwoLetterISOLanguageName).Order().ToList();

        Assert.All(FaqTexts.Sections, section => Assert.Equal(languages, section.Title.Keys.Order()));
        Assert.All(FaqTexts.Sections.SelectMany(section => section.Questions), question =>
        {
            Assert.Equal(languages, question.Question.Keys.Order());
            Assert.Equal(languages, question.Answer.Keys.Order());
            Assert.Single(question.Answer.Values.Select(answer => answer.Count).Distinct());
            foreach (var language in languages)
            {
                Assert.NotEmpty(question.Answer[language]);
                Assert.All([question.Question[language], .. question.Answer[language]], text =>
                    Assert.DoesNotContain("{", FaqTexts.Fill(text, key => texts.GetString(key, new CultureInfo(language)) ?? "{" + key)));
            }
        });
    }

    [Fact]
    public void Every_link_to_a_part_of_the_page_is_different()
    {
        var ids = FaqTexts.Sections.SelectMany(section => section.Questions.Select(question => question.Id).Prepend(section.Id)).ToList();

        Assert.Equal(ids.Distinct(), ids);
        // The lab and the exercises link to their parts.
        Assert.Contains("calls", ids);
        Assert.Contains("exercises", ids);
    }
}
