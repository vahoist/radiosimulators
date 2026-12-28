using System.Runtime.CompilerServices;
using RadioSimulator.Engine.Configuration;
using RadioSimulator.Ui.Radios;

namespace RadioSimulator.Ui.Tests;

public class VoiceMessagesTests
{
    [Fact]
    public void Every_language_has_its_own_sentence_and_a_recording()
    {
        var languages = Enum.GetValues<RadioLanguage>();

        Assert.Equal(languages.Length, languages.Select(VoiceMessages.TextOf).Distinct().Count());
        Assert.All(languages, language => Assert.True(File.Exists(Path.Combine(VoicesFolder(), Path.GetFileName(VoiceMessages.FileOf(language))))));
    }

    private static string VoicesFolder([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src", "RadioSimulator.Ui", "wwwroot", "voices");
}
