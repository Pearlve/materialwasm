// Adds the cross-origin isolation headers that threaded wasm needs, for hosts
// such as GitHub Pages that cannot set response headers. The page loads this
// file only when window.crossOriginIsolated is false. It registers this file as
// a service worker; the worker adds the two headers to same-origin GET
// responses, and the page reloads once into the isolated context.
//
// When the host already sends the headers (for example serve.js), this script
// resolves immediately and registers no worker.
(() => {
  if (typeof window === 'undefined') {
    self.addEventListener('install', () => self.skipWaiting());
    self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));
    self.addEventListener('fetch', (event) => {
      if (event.request.method !== 'GET') return;
      if (event.request.cache === 'only-if-cached' && event.request.mode !== 'same-origin') return;
      const url = new URL(event.request.url);
      if (url.origin !== self.location.origin) return;
      event.respondWith(fetch(event.request).then((response) => {
        if (response.status === 0 || response.type === 'opaque') return response;
        const headers = new Headers(response.headers);
        headers.set('Cross-Origin-Opener-Policy', 'same-origin');
        headers.set('Cross-Origin-Embedder-Policy', 'require-corp');
        return new Response(response.body, {
          status: response.status,
          statusText: response.statusText,
          headers,
        });
      }));
    });
    return;
  }

  if (window.crossOriginIsolated === true) {
    window.materialThreadsReady = Promise.resolve(true);
    return;
  }

  if (!('serviceWorker' in navigator) || !window.isSecureContext) {
    window.materialThreadsReady = Promise.resolve(false);
    return;
  }

  window.materialThreadsReady = new Promise((resolve) => {
    let finished = false;
    const finish = (value) => {
      if (finished) return;
      finished = true;
      resolve(value);
    };
    const reload = () => {
      try {
        const key = 'material-threads-reload';
        if (sessionStorage.getItem(key) === location.pathname) {
          finish(false);
          return;
        }
        sessionStorage.setItem(key, location.pathname);
      } catch {
        // Without session storage, still try one reload.
      }
      location.reload();
    };

    navigator.serviceWorker.addEventListener('controllerchange', reload, { once: true });
    const script = new URL('./coi-serviceworker.js', document.baseURI).href;
    const scope = new URL('./', document.baseURI).href;
    navigator.serviceWorker.register(script, { scope }).then((registration) => {
      if (registration.active && navigator.serviceWorker.controller) {
        reload();
        return;
      }
      let attempts = 0;
      const wait = () => {
        if (finished) return;
        if (window.crossOriginIsolated === true) {
          finish(true);
          return;
        }
        if (navigator.serviceWorker.controller || registration.active) {
          reload();
          return;
        }
        if (++attempts >= 50) {
          finish(false);
          return;
        }
        setTimeout(wait, 100);
      };
      setTimeout(wait, 100);
    }).catch(() => finish(false));
  });
})();
