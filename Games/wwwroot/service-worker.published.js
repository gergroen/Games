// Makes the published game work offline. The build lists every file with its hash in
// service-worker-assets.js, so each release gets its own complete cache and no old files stay behind.
// See https://aka.ms/blazor-offline-considerations

self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('activate', event => event.waitUntil(onActivate()));
self.addEventListener('fetch', event => event.respondWith(onFetch(event)));
self.addEventListener('message', event => { if (event.data === 'SKIP_WAITING') self.skipWaiting(); });

// Other sites on the same github.io domain share this storage, so only touch our own caches
const cacheNamePrefix = 'games-offline-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const offlineAssetsInclude = [/\.wasm$/, /\.html$/, /\.js$/, /\.json$/, /\.css$/, /\.png$/, /\.svg$/, /\.ico$/, /\.dat$/, /\.mp3$/];
const offlineAssetsExclude = [/^service-worker\.js$/, /^lib\/bootstrap\/(?!dist\/css\/bootstrap\.min\.css$)/];

const baseUrl = new URL('./', self.location);
const manifestUrls = new Set(self.assetsManifest.assets.map(asset => new URL(asset.url, baseUrl).href));

async function onInstall() {
    const requests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        .map(asset => new Request(asset.url, { integrity: asset.hash, cache: 'no-cache' }));
    const cache = await caches.open(cacheName);
    await cache.addAll(requests);
}

async function onActivate() {
    const names = await caches.keys();
    await Promise.all(names
        .filter(name => name.startsWith(cacheNamePrefix) && name !== cacheName)
        .map(name => caches.delete(name)));
}

async function onFetch(event) {
    if (event.request.method !== 'GET') return fetch(event.request);

    // Every page of the app is index.html; Blazor shows the right one
    const isPage = event.request.mode === 'navigate' && !manifestUrls.has(event.request.url);
    const cache = await caches.open(cacheName);
    const cached = await cache.match(isPage ? new URL('index.html', baseUrl).href : event.request);
    return cached ?? fetch(event.request);
}
