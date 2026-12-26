// In development, always fetch from the network and do not enable offline support.
// This is because caching would make development more difficult (changes would not
// be reflected on the first load after each change).
// The version that is published is service-worker.published.js.
self.addEventListener('fetch', () => { });
