// Speaks with the voices of the user's device. Voices that need an online service aren't used,
// so the simulator sends nothing anywhere and also works offline.

let voices;

function loadVoices() {
    return voices ??= new Promise(resolve => {
        const loaded = speechSynthesis.getVoices();
        if (loaded.length > 0) {
            resolve(loaded);
            return;
        }
        // Some browsers load the list later, and some have no voices at all.
        const finish = () => {
            clearTimeout(timeout);
            const list = speechSynthesis.getVoices();
            if (list.length === 0) {
                voices = undefined;
            }
            resolve(list);
        };
        const timeout = setTimeout(finish, 1000);
        speechSynthesis.addEventListener('voiceschanged', finish, { once: true });
    });
}

export async function speak(text, language, volume) {
    if (!('speechSynthesis' in window)) {
        return false;
    }

    const voice = (await loadVoices()).find(voice =>
        voice.localService && voice.lang.toLowerCase().split(/[-_]/)[0] === language);
    if (!voice) {
        return false;
    }

    // A new announcement replaces the one that is still playing.
    speechSynthesis.cancel();
    if (volume > 0) {
        const words = new SpeechSynthesisUtterance(text);
        words.voice = voice;
        words.lang = voice.lang;
        words.volume = volume;
        speechSynthesis.speak(words);
    }
    return true;
}

export function stop() {
    window.speechSynthesis?.cancel();
}
