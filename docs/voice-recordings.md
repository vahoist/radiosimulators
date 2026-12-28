# Voice recordings

One sentence per language of the radio, as text in [`VoiceMessages.cs`](../src/RadioSimulator.Ui/Radios/VoiceMessages.cs). They are synthesized, then filtered to sound like a radio channel. No real person says these words.

| File | Synthesizer | Voice data |
| --- | --- | --- |
| `en.mp3` | [Piper](https://github.com/rhasspy/piper/releases/tag/v0.0.2), voice `en-us-libritts-high`, speaker 10 | [LibriTTS](http://www.openslr.org/60/), CC BY 4.0 |
| `uk.mp3` | [Piper](https://github.com/rhasspy/piper/releases/tag/v0.0.2), voice `uk-lada-x-low` | [LADA](https://github.com/egorsmkv/ukrainian-tts-datasets/tree/main/lada), Apache 2.0 |
| `ru.mp3` | [eSpeak NG](https://github.com/espeak-ng/espeak-ng), voice `ru` | none, a formant synthesizer |
