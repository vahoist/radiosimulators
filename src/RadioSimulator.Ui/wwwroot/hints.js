// Shows what a button of a radio does, next to the button: under a mouse, with the keyboard focus, or after a tap while the
// user asks for it. The hint never takes a press, because CSS lets the pointer through.
const gap = 8;
const delay = 150;

// The listeners go away together with the radio.
export function listen(controls) {
    const hint = controls.querySelector(".button-hint");
    const [name, text] = hint.children;
    let shown;
    let timer;

    const partOf = event => event.target.closest?.("[data-hint]");
    const isAsking = () => controls.classList.contains("radio-asks");

    const hide = () => {
        clearTimeout(timer);
        shown = undefined;
        hint.hidden = true;
        removeEventListener("scroll", hide, true);
    };
    const show = part => {
        clearTimeout(timer);
        shown = part;
        name.textContent = part.dataset.hintName;
        text.textContent = part.dataset.hint;
        hint.hidden = false;
        const place = part.getBoundingClientRect();
        const width = document.documentElement.clientWidth;
        const left = place.left + place.width / 2 - hint.offsetWidth / 2;
        hint.style.left = `${Math.max(gap, Math.min(left, width - hint.offsetWidth - gap))}px`;
        // Above the button, where a finger doesn't cover it, or below when there is no room.
        const top = place.top - hint.offsetHeight - gap;
        hint.style.top = `${top >= gap ? top : place.bottom + gap}px`;
        addEventListener("scroll", hide, true);
    };

    controls.addEventListener("pointerover", event => {
        const part = partOf(event);
        if (event.pointerType !== "touch" && part && part !== shown) {
            clearTimeout(timer);
            timer = setTimeout(() => show(part), delay);
        }
    });
    controls.addEventListener("pointerout", event => {
        const part = partOf(event);
        if (event.pointerType !== "touch" && part && !part.contains(event.relatedTarget)) {
            hide();
        }
    });
    controls.addEventListener("focusin", event => {
        const part = partOf(event);
        if (part?.matches(":focus-visible")) {
            show(part);
        }
    });
    controls.addEventListener("focusout", event => {
        if (shown && partOf(event) === shown) {
            hide();
        }
    });

    // While the user asks, a press on a button shows its hint and doesn't reach the radio.
    const ask = event => {
        const part = partOf(event);
        if (part && isAsking()) {
            event.stopPropagation();
            show(part);
        }
    };
    controls.addEventListener("pointerdown", ask, true);
    controls.addEventListener("keydown", event => {
        if (event.key === "Escape") {
            hide();
        } else if (event.key === "Enter" || event.key === " ") {
            ask(event);
        }
    }, true);
    // A tap on another place takes the hint away.
    controls.closest(".radio-card")?.addEventListener("pointerdown", event => {
        if (!partOf(event)) {
            hide();
        }
    });
}
