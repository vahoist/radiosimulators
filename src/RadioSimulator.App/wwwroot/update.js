// Registers the service worker, and offers a new version once it has been downloaded.
(async () => {
    if (!('serviceWorker' in navigator)) {
        return;
    }

    const registration = await navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' });

    // The notice is part of the app's layout, so it appears only once the app has started.
    const findNotice = async () => {
        let notice;
        while (!(notice = document.getElementById('update-notice'))) {
            await new Promise(resolve => setTimeout(resolve, 200));
        }
        return notice;
    };

    const offerUpdate = async worker => {
        const notice = await findNotice();
        notice.querySelector('button').onclick = () => {
            navigator.serviceWorker.addEventListener('controllerchange', () => location.reload(), { once: true });
            worker.postMessage('activate-update');
        };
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
