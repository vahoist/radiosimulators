using RadioSimulator.Engine.Configuration;

namespace RadioSimulator.Ui.Radios;

/// <summary>What another radio says in a voice call. Each sentence is a recording in wwwroot/voices, made with a speech synthesizer: see docs/voice-recordings.md.</summary>
public static class VoiceMessages
{
    public static string TextOf(RadioLanguage language) => language switch
    {
        RadioLanguage.En => "How do you hear me? Tell me where you are now. Over.",
        RadioLanguage.Ru => "Как вы меня слышите? Сообщите, где вы сейчас. Приём.",
        RadioLanguage.Uk => "Як ви мене чуєте? Повідомте, де ви зараз. Прийом.",
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    public static string FileOf(RadioLanguage language) => $"./_content/RadioSimulator.Ui/voices/{language.Code()}.mp3";
}
