/* Service worker: rende l'app installabile e veloce da riaprire.
 * Mette in cache solo file del sito (mai /api, mai le pagine /sets né i siti esterni).
 * - file con hash nel nome (js/css): cache, non cambiano mai
 * - altri file statici (logo, icone): dalla cache, aggiornati in background
 * - pagine dell'app: sempre dalla rete; senza rete si apre l'ultima index.html vista */
const CACHE = 'opc-static-v1';
const SHELL = '/index.html';
const HASHED = /-[A-Z0-9]{8}\.(js|css)$/;

self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('activate', (e) => {
  e.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('fetch', (e) => {
  const req = e.request;
  if (req.method !== 'GET') return;
  const url = new URL(req.url);
  if (url.origin !== self.location.origin) return;
  const p = url.pathname;
  if (p.startsWith('/api/') || p === '/sw.js') return;

  if (req.mode === 'navigate') {
    // pagine generate dal server (/sets…) e file con estensione (.xml, .txt…) non sono l'app
    if (p.startsWith('/sets') || /\.[a-z0-9]+$/i.test(p)) return;
    e.respondWith(
      fetch(req)
        .then((res) => {
          if (res.ok && (res.headers.get('content-type') || '').includes('text/html')) {
            const copy = res.clone();
            caches.open(CACHE).then((c) => c.put(SHELL, copy));
          }
          return res;
        })
        .catch(() => caches.match(SHELL).then((r) => r || Response.error())),
    );
    return;
  }

  if (!/\.(js|css|png|ico|svg|webmanifest)$/.test(p)) return;

  if (HASHED.test(p)) {
    e.respondWith(
      caches.match(req).then(
        (hit) =>
          hit ||
          fetch(req).then((res) => {
            if (res.ok) {
              const copy = res.clone();
              caches.open(CACHE).then((c) => c.put(req, copy));
            }
            return res;
          }),
      ),
    );
    return;
  }

  e.respondWith(
    caches.match(req).then((hit) => {
      const net = fetch(req).then((res) => {
        if (res.ok) {
          const copy = res.clone();
          caches.open(CACHE).then((c) => c.put(req, copy));
        }
        return res;
      });
      return hit || net;
    }),
  );
});
