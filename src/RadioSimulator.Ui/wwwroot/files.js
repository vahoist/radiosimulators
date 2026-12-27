const storeName = "texts";

let database;

const promiseOf = request => new Promise((resolve, reject) => {
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
});

function open() {
    if (!database) {
        const request = indexedDB.open("radio-simulator", 1);
        request.onupgradeneeded = () => request.result.createObjectStore(storeName);
        database = promiseOf(request);
    }
    return database;
}

export async function read(key) {
    const store = (await open()).transaction(storeName).objectStore(storeName);
    return await promiseOf(store.get(key)) ?? null;
}

export async function write(key, text) {
    const transaction = (await open()).transaction(storeName, "readwrite");
    transaction.objectStore(storeName).put(text, key);
    await new Promise((resolve, reject) => {
        transaction.oncomplete = resolve;
        transaction.onabort = () => reject(transaction.error);
    });
}

export function download(fileName, text) {
    const link = document.createElement("a");
    link.href = URL.createObjectURL(new Blob([text], { type: "application/json" }));
    link.download = fileName;
    link.click();
    // The browser needs a moment to start the download.
    setTimeout(() => URL.revokeObjectURL(link.href), 10000);
}

// Some browsers share only well-known file types, so the file also gets the ending .txt there.
function shareable(fileName, text) {
    const files = [new File([text], fileName, { type: "application/json" }), new File([text], `${fileName}.txt`, { type: "text/plain" })];
    return files.find(file => navigator.canShare?.({ files: [file] }));
}

export const canShare = () => Boolean(shareable("lab.trbosim", "{}"));

export async function share(fileName, text) {
    try {
        await navigator.share({ files: [shareable(fileName, text)] });
    } catch (error) {
        // The user closed the menu.
        if (error.name !== "AbortError") {
            throw error;
        }
    }
}

export function listenForDrops(receiver) {
    const listeners = new AbortController();
    const options = { signal: listeners.signal };
    // A file field takes its files by itself.
    const isForPage = event => event.dataTransfer?.types.includes("Files") && !event.target.closest?.("input[type=file]");

    addEventListener("dragover", event => {
        if (isForPage(event)) {
            event.preventDefault();
        }
    }, options);
    addEventListener("drop", async event => {
        if (isForPage(event)) {
            event.preventDefault();
            const file = event.dataTransfer.files[0];
            await receiver.invokeMethodAsync("ReceiveDrop", file.name, await file.text());
        }
    }, options);
    return { stop: () => listeners.abort() };
}
