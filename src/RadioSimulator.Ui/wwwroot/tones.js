// The radio's tones. The manuals say which ones are high, low, short or continuous,
// but not how they sound exactly, so the frequencies and times here are our own.
// Each tone is a list of [frequency in Hz (0 = silence), time in ms].
const tones = {
    powerUp: [[1000, 120], [0, 40], [1500, 160]],
    positive: [[1600, 160]],
    negative: [[400, 220]],
    alert: [[1000, 250]],
    talkPermit: [[1200, 60], [0, 40], [1200, 60], [0, 40], [1200, 60]],
    key: [[1100, 40]],
    talkProhibit: [[350, 300]],
    passwordPrompt: [[900, 300]],
    emergencyAcknowledged: [[1000, 150], [1400, 150], [1000, 150], [1400, 150]],
    emergencyReceived: [[1800, 200], [900, 200], [1800, 200], [900, 200], [1800, 200], [900, 200]],
};

const loudest = 0.25;
const fade = 0.008;

let audio;
let continuous;

function start(name, volume, loop) {
    audio ??= new AudioContext();
    // Browsers keep the sound off until the user clicks something.
    audio.resume();

    const steps = tones[name];
    const oscillator = audio.createOscillator();
    const gain = audio.createGain();
    oscillator.connect(gain).connect(audio.destination);
    gain.gain.value = 0;

    let time = audio.currentTime;
    for (const [frequency, milliseconds] of steps) {
        const end = time + milliseconds / 1000;
        if (frequency > 0) {
            oscillator.frequency.setValueAtTime(frequency, time);
            // Short fades keep the tone from clicking.
            gain.gain.setTargetAtTime(volume * loudest, time, fade / 3);
            if (!loop) {
                gain.gain.setTargetAtTime(0, end - fade, fade / 3);
            }
        }
        time = end;
    }

    oscillator.start();
    if (!loop) {
        oscillator.stop(time + fade);
    }
    return { name, oscillator, gain };
}

export function play(name, volume) {
    start(name, volume, false);
}

export function playContinuously(name, volume) {
    if (continuous?.name === name) {
        continuous.gain.gain.setTargetAtTime(volume * loudest, audio.currentTime, fade);
        return;
    }
    stop();
    continuous = start(name, volume, true);
}

export function stop() {
    if (continuous) {
        continuous.gain.gain.cancelScheduledValues(audio.currentTime);
        continuous.gain.gain.setTargetAtTime(0, audio.currentTime, fade / 3);
        continuous.oscillator.stop(audio.currentTime + fade * 2);
        continuous = undefined;
    }
}
