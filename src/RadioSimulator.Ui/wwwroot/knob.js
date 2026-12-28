const arrows = { ArrowLeft: -1, ArrowDown: -1, ArrowRight: 1, ArrowUp: 1 };

// The listeners go away together with the knob element.
export function listen(element, knob, clickPixels) {
    // The finger on the knob: its id, the place of the last click, and whether it has turned the knob.
    let finger;
    let isKeyHeld = false;

    element.addEventListener("pointerdown", event => {
        if (event.button === 0 && !finger) {
            finger = { id: event.pointerId, x: event.clientX, hasTurned: false };
            element.setPointerCapture(event.pointerId);
            knob.invokeMethodAsync("Hold");
        }
    });
    element.addEventListener("pointermove", event => {
        if (event.pointerId !== finger?.id) {
            return;
        }
        const clicks = Math.trunc((event.clientX - finger.x) / clickPixels);
        if (clicks !== 0) {
            finger.x += clicks * clickPixels;
            finger.hasTurned = true;
            knob.invokeMethodAsync("Turn", clicks);
        }
    });
    element.addEventListener("pointerup", event => {
        if (event.pointerId === finger?.id) {
            if (!finger.hasTurned) {
                knob.invokeMethodAsync("Press");
            }
            knob.invokeMethodAsync("Release");
            finger = undefined;
        }
    });
    // The browser takes the finger away when it scrolls the page.
    for (const end of ["pointercancel", "lostpointercapture"]) {
        element.addEventListener(end, event => {
            if (event.pointerId === finger?.id) {
                knob.invokeMethodAsync("Release");
                finger = undefined;
            }
        });
    }
    element.addEventListener("keydown", event => {
        const step = arrows[event.key];
        if (step) {
            // The arrow keys would scroll the page.
            event.preventDefault();
            knob.invokeMethodAsync("Turn", step);
        } else if ((event.key === "Enter" || event.key === " ") && !event.repeat) {
            event.preventDefault();
            isKeyHeld = true;
            knob.invokeMethodAsync("Hold");
            knob.invokeMethodAsync("Press");
        }
    });
    for (const end of ["keyup", "blur"]) {
        element.addEventListener(end, () => {
            if (isKeyHeld) {
                isKeyHeld = false;
                knob.invokeMethodAsync("Release");
            }
        });
    }
}
