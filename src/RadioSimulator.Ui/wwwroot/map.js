const arrows = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };

const sizeKey = "map-size";

// In pixels. The labels of three radios still fit next to each other.
const smallestSize = 320;
const sizeStep = 32;

// The share of the map that one press on an arrow key moves it.
const moveStep = 0.1;

const markerOf = event => event.target.closest(".marker");

// The listeners go away together with the map element.
export function listen(map, lab) {
    const fingers = new Map();
    let dragged;

    const shareOf = (x, y) => {
        const area = map.getBoundingClientRect();
        return [(x - area.left) / area.width, (y - area.top) / area.height];
    };
    // The middle of the fingers or the mouse, and the distance between two fingers.
    const grip = () => {
        const [first, second = first] = [...fingers.values()];
        return { x: (first.x + second.x) / 2, y: (first.y + second.y) / 2, distance: Math.hypot(first.x - second.x, first.y - second.y) };
    };
    // The width and the distance at the start of a pinch.
    let pinch;
    const startPinch = () => pinch = fingers.size === 2 ? { width: Number(map.dataset.width), distance: grip().distance } : undefined;

    map.addEventListener("pointerdown", event => {
        if (event.button !== 0 || dragged || fingers.size === 2 || event.target.closest(".map-handle")) {
            return;
        }
        const marker = markerOf(event);
        if (marker && fingers.size === 0) {
            dragged = marker;
            marker.setPointerCapture(event.pointerId);
            return;
        }
        fingers.set(event.pointerId, { x: event.clientX, y: event.clientY });
        map.setPointerCapture(event.pointerId);
        startPinch();
    });
    map.addEventListener("pointermove", event => {
        if (dragged?.isConnected) {
            lab.invokeMethodAsync("MoveTo", Number(dragged.dataset.id), ...shareOf(event.clientX, event.clientY));
        } else if (fingers.has(event.pointerId)) {
            const before = grip();
            fingers.set(event.pointerId, { x: event.clientX, y: event.clientY });
            const now = grip();
            lab.invokeMethodAsync("MoveArea", (now.x - before.x) / map.clientWidth, (now.y - before.y) / map.clientHeight);
            if (pinch?.distance > 0 && now.distance > 0) {
                lab.invokeMethodAsync("ZoomTo", pinch.width * pinch.distance / now.distance, ...shareOf(now.x, now.y));
            }
        }
    });
    for (const end of ["pointerup", "pointercancel"]) {
        map.addEventListener(end, event => {
            dragged = undefined;
            fingers.delete(event.pointerId);
            startPinch();
        });
    }
    // Two fingers move and zoom the map, not the page.
    for (const touch of ["touchstart", "touchmove"]) {
        map.addEventListener(touch, event => {
            if (event.touches.length > 1 && event.cancelable) {
                event.preventDefault();
            }
        }, { passive: false });
    }
    // Without Ctrl the wheel scrolls the page past the map. A pinch on a touchpad also comes as a wheel with Ctrl.
    let turned = 0;
    map.addEventListener("wheel", event => {
        if (!event.ctrlKey && !event.metaKey) {
            return;
        }
        event.preventDefault();
        // A touchpad sends many small turns.
        turned += event.deltaMode === 0 ? event.deltaY : event.deltaY * 40;
        if (Math.abs(turned) >= 30) {
            lab.invokeMethodAsync("Zoom", turned < 0, ...shareOf(event.clientX, event.clientY));
            turned = 0;
        }
    }, { passive: false });
    map.addEventListener("keydown", event => {
        const marker = markerOf(event);
        const arrow = arrows[event.key];
        if (event.ctrlKey || event.metaKey || event.altKey) {
            return;
        }
        if (marker && arrow) {
            // The arrow keys would scroll the page.
            event.preventDefault();
            lab.invokeMethodAsync("MoveBy", Number(marker.dataset.id), ...arrow);
        } else if (event.target === map && arrow) {
            event.preventDefault();
            lab.invokeMethodAsync("MoveArea", ...arrow.map(step => -step * moveStep));
        } else if (event.target === map && ["+", "=", "-"].includes(event.key)) {
            lab.invokeMethodAsync("Zoom", event.key !== "-", 0.5, 0.5);
        }
    });
    resize(map);
}

// The user drags the corner of the map. The browser remembers the size.
function resize(map) {
    const section = map.closest(".map-section");
    const handle = map.querySelector(".map-handle");
    const widest = () => section.parentElement.clientWidth;
    const narrowest = () => Math.min(smallestSize, widest());

    const tell = () => {
        const room = widest() - narrowest();
        handle.setAttribute("aria-valuenow", room > 0 ? Math.round(100 * (section.clientWidth - narrowest()) / room) : 100);
    };
    const show = size => {
        section.style.width = size ? `${size}px` : "";
        section.classList.toggle("map-resized", Boolean(size));
        tell();
    };
    const change = size => {
        show(Math.round(Math.min(Math.max(size, narrowest()), widest())));
        save(section.style.width);
    };

    show(read());
    let start;
    handle.addEventListener("pointerdown", event => {
        if (event.button === 0) {
            start = { x: event.clientX, y: event.clientY + scrollY, size: section.clientWidth };
            handle.setPointerCapture(event.pointerId);
        }
    });
    handle.addEventListener("pointermove", event => {
        if (start) {
            const [right, down] = [event.clientX - start.x, (event.clientY + scrollY - start.y) * map.clientWidth / map.clientHeight];
            change(start.size + (Math.abs(right) > Math.abs(down) ? right : down));
        }
    });
    for (const end of ["pointerup", "pointercancel"]) {
        handle.addEventListener(end, () => start = undefined);
    }
    handle.addEventListener("keydown", event => {
        const size = {
            ArrowRight: section.clientWidth + sizeStep, ArrowUp: section.clientWidth + sizeStep,
            ArrowLeft: section.clientWidth - sizeStep, ArrowDown: section.clientWidth - sizeStep,
            Home: 0, End: widest(),
        }[event.key];
        if (size !== undefined) {
            event.preventDefault();
            change(size);
        }
    });
    const reset = () => {
        show();
        save();
    };
    handle.addEventListener("dblclick", reset);
    section.querySelector(".map-default-size").addEventListener("click", () => {
        reset();
        // The button disappears, so the focus goes to the thing that it has changed.
        map.focus({ preventScroll: true });
    });
}

function read() {
    try {
        return parseInt(localStorage.getItem(sizeKey)) || 0;
    } catch {
        // Browsers that block storage start with the default size.
        return 0;
    }
}

function save(size) {
    try {
        if (size) {
            localStorage.setItem(sizeKey, size);
        } else {
            localStorage.removeItem(sizeKey);
        }
    } catch {
        // The size still works until the page closes.
    }
}
