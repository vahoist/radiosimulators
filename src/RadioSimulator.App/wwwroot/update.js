// Makes the app work offline, installs it, and offers a new version once it has been downloaded.
// The home page shows the state through window.offlineUse, see OfflineStatus.razor.
(() => {
    const checkInterval = 60 * 60 * 1000;
    const isInstalled = () => matchMedia('(display-mode: standalone)').matches || navigator.standalone === true;

    // offline is 'preparing', 'ready', 'failed', 'insecure' or 'unsupported'.
    const state = { offline: 'preparing', canInstall: false, installed: isInstalled() };
    const receivers = new Set();
    const change = changes => {
        Object.assign(state, changes);
        receivers.forEach(receiver => receiver.invokeMethodAsync('ShowOfflineState', state));
    };

    let installPrompt;
    let lastCheck = 0;

    window.offlineUse = {
        watch: receiver => {
            receivers.add(receiver);
            return state;
        },
        unwatch: receiver => receivers.delete(receiver),
        install: async () => {
            const prompt = installPrompt;
            // The browser accepts a prompt only once, and sends a new one if the person declines.
            installPrompt = null;
            change({ canInstall: false });
            await prompt?.prompt();
        },
        // Returns 'found', 'none' or 'failed'.
        check: async () => {
            try {
                const registration = await checkForUpdate();
                // The person may have chosen "Later" before.
                if (registration.waiting && navigator.serviceWorker.controller) {
                    offerUpdate(registration.waiting);
                }
                return registration.installing || registration.waiting ? 'found' : 'none';
            } catch {
                return 'failed';
            }
        }
    };

    addEventListener('beforeinstallprompt', event => {
        event.preventDefault();
        installPrompt = event;
        change({ canInstall: true });
    });
    addEventListener('appinstalled', () => {
        change({ canInstall: false, installed: true });
        keepFiles();
    });

    // Asks the browser not to delete the app and the saved labs when the disk is nearly full.
    const keepFiles = () => navigator.storage?.persist?.().catch(() => { });

    const activate = worker => {
        navigator.serviceWorker.addEventListener('controllerchange', () => location.reload(), { once: true });
        worker.postMessage('activate-update');
    };

    // The notice is part of the app's layout, so it appears only once the app has started.
    const findNotice = async () => {
        for (let attempt = 0; attempt < 75; attempt++) {
            const notice = document.getElementById('update-notice');
            if (notice) {
                return notice;
            }
            await new Promise(resolve => setTimeout(resolve, 200));
        }
        return null;
    };

    const offerUpdate = async worker => {
        const notice = await findNotice();
        if (!notice) {
            // The current version can't start, so there is no work to lose and the new one may fix it.
            activate(worker);
            return;
        }
        const [updateNow, later] = notice.querySelectorAll('button');
        updateNow.onclick = () => activate(worker);
        // The browser starts the new version by itself after all windows of the app are closed.
        later.onclick = () => notice.hidden = true;
        notice.hidden = false;
    };

    const watchedWorkers = new WeakSet();
    const watch = worker => {
        if (!worker || watchedWorkers.has(worker)) {
            return;
        }
        watchedWorkers.add(worker);
        worker.addEventListener('statechange', () => {
            // Without a controller this is the first visit, so there is nothing to update.
            if (worker.state === 'installed' && navigator.serviceWorker.controller) {
                offerUpdate(worker);
            }
            if (worker.state === 'activated') {
                change({ offline: 'ready' });
            }
            // The download was interrupted. The next check tries again.
            if (worker.state === 'redundant' && state.offline === 'preparing') {
                change({ offline: 'failed' });
            }
        });
    };

    const watchedRegistrations = new WeakSet();
    const register = async () => {
        const registration = await navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' });
        if (registration.active) {
            change({ offline: 'ready' });
        } else if (state.offline === 'failed') {
            change({ offline: 'preparing' });
        }
        if (!watchedRegistrations.has(registration)) {
            watchedRegistrations.add(registration);
            registration.addEventListener('updatefound', () => watch(registration.installing));
            if (registration.waiting && navigator.serviceWorker.controller) {
                offerUpdate(registration.waiting);
            }
        }
        watch(registration.installing);
        return registration;
    };

    // Registers again, because the browser forgets a registration whose first download failed.
    const checkForUpdate = async () => {
        const registration = await register();
        await registration.update();
        lastCheck = Date.now();
        return registration;
    };

    const checkQuietly = () => {
        if (navigator.onLine) {
            checkForUpdate().catch(() => { });
        }
    };

    // Browsers allow offline use only on a secure address.
    const openSecureAddress = async () => {
        const secureAddress = location.href.replace(/^http:/, 'https:');
        const saved = await indexedDB.databases();
        if (saved.some(database => database.name === 'radio-simulator')) {
            // The secure address can't see a lab that was saved here, so the person saves it to a file first.
            return;
        }
        // This fails if the server has no secure address.
        await fetch(secureAddress, { mode: 'no-cors' });
        location.replace(secureAddress);
    };

    if (!isSecureContext) {
        change({ offline: 'insecure' });
        openSecureAddress().catch(() => { });
        return;
    }
    if (!('serviceWorker' in navigator)) {
        change({ offline: 'unsupported' });
        return;
    }

    register().catch(() => {
        if (state.offline === 'preparing') {
            change({ offline: 'failed' });
        }
    });
    if (state.installed) {
        keepFiles();
    }

    // An installed app can stay open for days, so opening it is not the only moment to check.
    addEventListener('online', checkQuietly);
    setInterval(checkQuietly, checkInterval);
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'visible' && Date.now() - lastCheck > checkInterval) {
            checkQuietly();
        }
    });
})();
