import { TestBed } from '@angular/core/testing';
import { Auth } from './auth';
import { Store } from './store';

/** Ospite: login attivo sul server ma nessuna sessione → si vedono solo i dati condivisi. */
function stubGuestFetch() {
  const calls: { url: string; method: string }[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string, init?: RequestInit) => {
      calls.push({ url, method: init?.method ?? 'GET' });
      const body = url.includes('auth/config')
        ? { enabled: true, url: 'http://localhost:9999', anonKey: 'k' }
        : url.endsWith('catalog')
          ? []
          : url.endsWith('meta')
            ? { count: 0, updatedAt: null }
            : url.endsWith('prices')
              ? { updatedAt: null, currency: 'EUR', prices: {} }
              : {};
      return new Response(JSON.stringify(body), { status: 200, headers: { 'content-type': 'application/json' } });
    }),
  );
  return calls;
}

const settle = () => new Promise((r) => setTimeout(r, 50));

describe('modalità ospite', () => {
  let calls: { url: string; method: string }[];
  let store: Store;
  let auth: Auth;

  beforeEach(async () => {
    localStorage.clear();
    calls = stubGuestFetch();
    TestBed.configureTestingModule({});
    auth = TestBed.inject(Auth);
    store = TestBed.inject(Store);
    await settle();
    TestBed.tick();
    await settle();
  });

  afterEach(() => vi.unstubAllGlobals());

  it('senza sessione si sfoglia come ospite, senza schermata di accesso', () => {
    expect(auth.isGuest()).toBe(true);
    expect(auth.showLogin()).toBe(false);
  });

  it('carica solo catalogo e meta (mai prezzi né dati personali)', () => {
    const urls = calls.map((c) => c.url);
    expect(urls.some((u) => u.endsWith('/api/catalog'))).toBe(true);
    expect(urls.some((u) => /\/api\/(collection|wishlist|holdings|snapshots|decks|me)$/.test(u))).toBe(false);
    expect(urls.some((u) => u.endsWith('/api/prices'))).toBe(false);
    expect(store.loaded()).toBe(true);
    expect(store.me().owner).toBe(false);
  });

  it('una modifica non parte: apre l\'accesso', () => {
    const before = calls.length;

    store.setQty('OP01-001', 2);
    store.setWanted('OP01-001', 1);

    expect(calls.length).toBe(before);
    expect(store.collection()).toEqual({});
    expect(auth.showLogin()).toBe(true);
  });

  it('"Continua senza account" torna a sfogliare', () => {
    auth.openLogin();
    expect(auth.showLogin()).toBe(true);

    auth.closeLogin();

    expect(auth.showLogin()).toBe(false);
    expect(auth.isGuest()).toBe(true);
  });
});
