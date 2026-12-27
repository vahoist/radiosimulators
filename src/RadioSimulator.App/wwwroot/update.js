// Registers the service worker, and offers a new version once it has been downloaded.
(async () => {
    if (!('serviceWorker' in navigator)) {
        return;
    }

    const registration = await navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' });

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
        notice.querySelector('button').onclick = () => activate(worker);
        notice.hidden = false;
    };

    // Without a controller this is the first visit, so there is nothing to update.
    const watch = worker => worker.addEventListener('statechange', () => {
        if (worker.state === 'installed' && navigator.serviceWorker.controller) {
            offerUpdate(worker);
        }
    });

    if (registration.waiting && navigator.serviceWorker.controller) {
        offerUpdate(registration.waiting);
    }
    if (registration.installing) {
        watch(registration.installing);
    }
    registration.addEventListener('updatefound', () => watch(registration.installing));
})();
