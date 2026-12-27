// The key works by its place, so it is the same in every keyboard layout.
const talkKey = "KeyT";

let listeners;

export function listen(talk) {
    stop();
    listeners = new AbortController();
    const options = { signal: listeners.signal };
    let isHeld = false;

    const release = () => {
        if (isHeld) {
            isHeld = false;
            talk.invokeMethodAsync("Release");
        }
    };

    addEventListener("keydown", event => {
        const isTyping = event.target.matches?.("input, select, textarea");
        if (event.code === talkKey && !isHeld && !isTyping && !event.ctrlKey && !event.altKey && !event.metaKey) {
            isHeld = true;
            talk.invokeMethodAsync("Press");
        }
    }, options);
    addEventListener("keyup", event => event.code === talkKey && release(), options);
    addEventListener("blur", release, options);
}

export function stop() {
    listeners?.abort();
}
