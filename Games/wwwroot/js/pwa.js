// Registers the service worker and offers new versions to the player.
if ('serviceWorker' in navigator) {
    // Only an update may reload the page, not the very first installation
    const isUpdate = navigator.serviceWorker.controller !== null;
    let reloading = false;
    navigator.serviceWorker.addEventListener('controllerchange', () => {
        if (!isUpdate || reloading) return;
        reloading = true;
        location.reload();
    });

    navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' }).then(registration => {
        const offerUpdate = () => {
            if (registration.waiting && navigator.serviceWorker.controller) showUpdateToast(registration.waiting);
        };
        offerUpdate();
        registration.addEventListener('updatefound', () => {
            registration.installing.addEventListener('statechange', offerUpdate);
        });
        setInterval(() => registration.update().catch(() => { }), 30 * 60 * 1000);
    }).catch(error => console.warn('Service worker registration failed; the game does not work offline.', error));

    function showUpdateToast(worker) {
        if (document.querySelector('.update-toast')) return;
        const toast = document.createElement('div');
        toast.className = 'update-toast';
        toast.setAttribute('role', 'alert');
        toast.innerHTML = `
            <p>A new version is available.</p>
            <button type="button" class="btn btn-light btn-sm">Update now</button>
            <button type="button" class="btn btn-outline-light btn-sm">Later</button>`;
        const [update, later] = toast.querySelectorAll('button');
        update.addEventListener('click', () => worker.postMessage('SKIP_WAITING'));
        later.addEventListener('click', () => toast.remove());
        document.body.append(toast);
    }
}
