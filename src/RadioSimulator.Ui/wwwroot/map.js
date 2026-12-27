const arrows = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };

const markerOf = event => event.target.closest(".marker");

// The listeners go away together with the map element.
export function listen(map, lab) {
    let dragged;

    map.addEventListener("pointerdown", event => {
        dragged = event.button === 0 ? markerOf(event) : undefined;
        dragged?.setPointerCapture(event.pointerId);
    });
    map.addEventListener("pointermove", event => {
        if (dragged?.isConnected) {
            const area = map.getBoundingClientRect();
            lab.invokeMethodAsync(
                "MoveTo", Number(dragged.dataset.id), (event.clientX - area.left) / area.width, (event.clientY - area.top) / area.height);
        }
    });
    for (const end of ["pointerup", "pointercancel"]) {
        map.addEventListener(end, () => dragged = undefined);
    }
    map.addEventListener("keydown", event => {
        const marker = markerOf(event);
        const arrow = arrows[event.key];
        if (marker && arrow) {
            // The arrow keys would scroll the page.
            event.preventDefault();
            lab.invokeMethodAsync("MoveBy", Number(marker.dataset.id), ...arrow);
        }
    });
}
