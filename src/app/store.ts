import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Auth, authHook } from './auth';

export interface RawCard {
  card_set_id: string;
  card_image_id: string;
  card_name: string;
  set_name?: string;
  rarity?: string;
  card_color?: string;
  card_type?: string;
  card_image?: string;
  card_cost?: string | null;
  card_power?: string | null;
  counter_amount?: string | null;
  attribute?: string | null;
  sub_types?: string | null;
  market_price?: string | null;
}

export interface Version {
  imageId: string;
  label: string;
  rarity: string;
  image: string;
  price: number;
  est?: boolean;
}

export interface Card {
  code: string;
  name: string;
  type: string;
  color: string;
  cost: string;
  power: string;
  counter: string;
  attribute: string;
  subTypes: string;
  versions: Version[];
}

export interface CardSet {
  key: string;
  label: string;
  name: string;
  cards: Card[];
}

export interface Cached<T> {
  fetchedAt: string;
  data: T;
}
export interface MetaRow {
  rank: number;
  id: number;
  name: string;
  colors: string;
  leader: string;
  leaderCode: string;
  image: string;
  points: number;
  share: number;
}
export interface DeckStats {
  id: number;
  name: string;
  core: { code: string; qty: number; pct: number }[];
  results: { tournament: string; tournamentId: number; format: string; place: string; player: string; listId: number }[];
}
export interface Holding {
  buy: number;
  since: string;
}

export interface Snapshot {
  date: string;
  value: number;
  cost: number;
  copies: number;
  currency: string;
}

export interface VersionRef {
  imageId: string;
  code: string;
  name: string;
  label: string;
  rarity: string;
  image: string;
  price: number;
  est: boolean;
  setKey: string;
}

const RARITY_ORDER = ['L', 'C', 'UC', 'R', 'SR', 'SEC', 'SP', 'TR', 'P', 'PR'];
export interface PortfolioRow extends VersionRef {
  qty: number;
  buy: number;
  since: string;
  now: number;
  gain: number;
}

export const rarityRank = (r: string) => {
  const i = RARITY_ORDER.indexOf(r.toUpperCase());
  return i < 0 ? 99 : i;
};

export interface TopRow {
  code: string; colors: string[]; players: number; events: number; wins: number; topCut: number; last: string;
  share: number; topCutShare: number; conversion: number;
}
export interface TopMeta { fetchedAt: string; sets: string[]; set: string; size: string; events: number; players: number; rows: TopRow[] }
export interface TopDetail {
  fetchedAt: string; decks: number;
  core: { code: string; pct: number; qty: number }[];
  results: { tournament: string; date: string; players: number; place: number; player: string; text: string }[];
}
export interface ListData {
  id: number;
  name: string;
  cards: { code: string; qty: number }[];
  text: string;
}

export interface Deck {
  id: string;
  name: string;
  list: string;
}

export interface DeckLine {
  code: string;
  qty: number;
}

export interface CompareRow {
  code: string;
  name: string;
  need: number;
  owned: number;
  missing: number;
  known: boolean;
  price: number;
}

const API = '/api/';

async function call<T>(path: string, init?: RequestInit): Promise<T> {
  const token = await authHook.token();
  const headers = new Headers(init?.headers);
  if (token) headers.set('Authorization', 'Bearer ' + token);
  const res = await fetch(API + path, { ...init, headers });
  if (res.status === 401) authHook.unauthorized();
  if (!res.ok) {
    let detail = '';
    try {
      detail = ((await res.json()) as { detail?: string }).detail ?? '';
    } catch {
      /* corpo non JSON */
    }
    throw new Error(detail || `HTTP ${res.status}`);
  }
  return res.status === 204 ? (undefined as T) : ((await res.json()) as T);
}

const json = (method: string, body: unknown): RequestInit => ({
  method,
  headers: { 'content-type': 'application/json' },
  body: JSON.stringify(body),
});

const USD_EUR = 0.86;
const natural = (a: string, b: string) => a.localeCompare(b, 'en', { numeric: true });
const setOrder = ['OP', 'EB', 'PRB', 'ST', 'P'];
const prefixRank = (key: string) => {
  const i = setOrder.indexOf(key.replace(/\d+$/, ''));
  return i === -1 ? 99 : i;
};

const isBaseId = (id: string) => !/_[a-z]+\d+$/i.test(id);
const normName = (n: string) => n.toLowerCase().replace(/[^a-z0-9]/g, '');
const prefixOf = (r: RawCard) => (r.card_set_id ?? '').split('-')[0].toUpperCase();

/** Assegna ogni versione al set di uscita (SP, ristampe PRB, alt art dei mazzi), le carte base restano nel set del codice. */
function releaseKeyer(rows: RawCard[]) {
  const cnt = new Map<string, Map<string, number>>();
  const homeNames = new Map<string, Set<string>>();
  const label = new Map<string, Map<string, number>>();
  for (const r of rows) {
    if (!isBaseId(r.card_image_id ?? '')) continue;
    const n = normName(r.set_name ?? '');
    const p = prefixOf(r);
    const c = cnt.get(n) ?? cnt.set(n, new Map()).get(n)!;
    c.set(p, (c.get(p) ?? 0) + 1);
    (homeNames.get(p) ?? homeNames.set(p, new Set()).get(p)!).add(n);
  }
  const keyByName = new Map<string, string | null>();
  const resolve = (raw: string): string | null => {
    const n = normName(raw);
    if (keyByName.has(n)) return keyByName.get(n)!;
    let k: string | null = null;
    if (n === 'premiumboosterthebest') k = 'PRB01';
    else if (n === 'premiumboosterthebestvol2') k = 'PRB02';
    else if (/promo/i.test(raw)) k = 'P';
    else if (/Three Brothers/i.test(raw)) k = 'ST13';
    else if (/Three Captains/i.test(raw)) k = 'ST10';
    else if (/Gear 5/i.test(raw)) k = 'ST21';
    else if (/Luffy & Ace/i.test(raw)) k = 'ST30';
    else {
      const m = raw.match(/^Starter Deck (\d+)/i) ?? raw.match(/^(OP|EB)(\d+)/i);
      if (m) k = m.length === 2 ? 'ST' + m[1].padStart(2, '0') : m[1].toUpperCase() + m[2].padStart(2, '0');
      else {
        const c = cnt.get(n);
        if (c) k = [...c.entries()].sort((a, b) => b[1] - a[1])[0][0];
      }
    }
    keyByName.set(n, k);
    return k;
  };
  const keyOf = (r: RawCard): string => {
    const p = prefixOf(r);
    if (isBaseId(r.card_image_id ?? '')) return p;
    const n = normName(r.set_name ?? '');
    if (homeNames.get(p)?.has(n)) return p;
    return resolve(r.set_name ?? '') ?? p;
  };
  for (const r of rows) {
    const k = keyOf(r);
    const m = label.get(k) ?? label.set(k, new Map()).get(k)!;
    const nm = r.set_name ?? '';
    m.set(nm, (m.get(nm) ?? 0) + (isBaseId(r.card_image_id ?? '') && prefixOf(r) === k ? 10 : 1));
  }
  const nameOf = (k: string) => {
    const m = label.get(k);
    return m ? [...m.entries()].sort((a, b) => b[1] - a[1])[0][0] : k;
  };
  return { keyOf, nameOf };
}

function versionLabel(imageId: string, name: string): string {
  const m = imageId.match(/_([a-z]+)(\d+)$/i);
  if (!m) return 'Base';
  const kind = m[1].toLowerCase();
  const n = m[2];
  const tag = name.match(/\(([^)]+)\)\s*$/)?.[1] ?? '';
  if (kind === 'p') return tag && !/^(\d+|Alternate Art|Alt Art|Parallel)/i.test(tag) ? tag : `Parallel ${n}`;
  if (kind === 'r') return `Reprint ${n}`;
  const paren = name.match(/\(([^)]+)\)\s*$/);
  return paren ? paren[1] : `${kind.toUpperCase()} ${n}`;
}

@Injectable({ providedIn: 'root' })
export class Store {
  readonly catalog = signal<RawCard[]>([]);
  readonly collection = signal<Record<string, number>>({});
  readonly wishlist = signal<Record<string, number>>({});
  readonly holdings = signal<Record<string, Holding>>({});
  readonly snapshots = signal<Snapshot[]>([]);
  readonly keep = signal(Number(localStorage.getItem('optcg.keep')) || 4);
  readonly focusDeck = signal<string | null>(null);
  readonly decks = signal<Deck[]>([]);
  readonly ct = signal<{ updatedAt: string | null; currency: string; prices: Record<string, number> }>({
    updatedAt: null,
    currency: 'EUR',
    prices: {},
  });
  readonly ctActive = computed(() => Object.keys(this.ct().prices).length > 0);
  readonly priceSource = computed(() => (this.ctActive() ? 'CardTrader (€)' : 'optcgapi ($)'));

  priceOf(imageId: string, marketPrice?: string | null): number {
    const usd = parseFloat(marketPrice ?? '') || 0;
    if (!this.ctActive()) return usd;
    return this.ct().prices[imageId] ?? usd * USD_EUR;
  }

  /** true se il prezzo è stimato da optcgapi ($ convertito) perché CardTrader non ha questa versione */
  priceEst(imageId: string): boolean {
    return this.ctActive() && this.ct().prices[imageId] === undefined;
  }

  readonly ownedByCode = computed(() => {
    const col = this.collection();
    const m = new Map<string, number>();
    for (const r of this.catalog()) {
      const q = col[r.card_image_id] ?? 0;
      if (q > 0) m.set(r.card_set_id, (m.get(r.card_set_id) ?? 0) + q);
    }
    return m;
  });

  readonly imageByCode = computed(() => {
    const m = new Map<string, string>();
    for (const r of this.catalog()) {
      if (!r.card_image) continue;
      if (r.card_image_id === r.card_set_id || !m.has(r.card_set_id)) m.set(r.card_set_id, r.card_image);
    }
    return m;
  });

  readonly priceByCode = computed(() => {
    const m = new Map<string, number>();
    for (const r of this.catalog()) {
      const p = this.priceOf(r.card_image_id, r.market_price);
      if (p <= 0) continue;
      const cur = m.get(r.card_set_id);
      if (cur === undefined || p < cur) m.set(r.card_set_id, p);
    }
    return m;
  });

  money(n: number): string {
    return (this.ctActive() ? '€' : '$') + n.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  }

  /** imageId della versione base di ogni codice (usato per la wishlist dai mazzi) */
  readonly baseImageByCode = computed(() => {
    const m = new Map<string, string>();
    for (const r of this.catalog()) {
      if (r.card_image_id === r.card_set_id || !m.has(r.card_set_id)) m.set(r.card_set_id, r.card_image_id);
    }
    return m;
  });

  readonly typeByCode = computed(() => {
    const m = new Map<string, string>();
    for (const r of this.catalog()) if (r.card_type && !m.has(r.card_set_id)) m.set(r.card_set_id, r.card_type);
    return m;
  });

  readonly nameByCode = computed(() => {
    const m = new Map<string, string>();
    for (const r of this.catalog()) {
      if (!m.has(r.card_set_id)) {
        m.set(r.card_set_id, (r.card_name ?? '').replace(/\s*\((Parallel|Alternate Art|Alt Art|Promo)[^)]*\)\s*$/i, ''));
      }
    }
    return m;
  });

  readonly preview = signal<{ src: string; left: number; top: number } | null>(null);

  showPreview(ev: MouseEvent, src: string) {
    if (!src) return;
    const r = (ev.currentTarget as HTMLElement).getBoundingClientRect();
    const w = 400;
    const h = 560;
    const gap = 12;
    let left = r.right + gap;
    if (left + w > window.innerWidth - 8) left = r.left - gap - w;
    if (left < 8) left = Math.max(8, (window.innerWidth - w) / 2);
    const top = Math.min(Math.max(8, r.top + r.height / 2 - h / 2), Math.max(8, window.innerHeight - h - 8));
    this.preview.set({ src, left, top });
  }

  hidePreview() {
    this.preview.set(null);
  }

  readonly loaded = signal(false);
  readonly offline = signal(false);
  readonly toasts = signal<{ id: number; text: string; kind: 'ok' | 'info' | 'err'; key?: string }[]>([]);
  private toastId = 0;

  notify(text: string, kind: 'ok' | 'info' | 'err' = 'ok', key?: string) {
    const id = ++this.toastId;
    this.toasts.update((t) => [...(key ? t.filter((x) => x.key !== key) : t), { id, text, kind, key }]);
    setTimeout(() => this.dismiss(id), 10000);
  }

  dismiss(id: number) {
    this.toasts.update((t) => t.filter((x) => x.id !== id));
  }
  readonly meta = signal<{ count: number; updatedAt: string | null }>({ count: 0, updatedAt: null });

  private snapTimer: ReturnType<typeof setTimeout> | undefined;

  private readonly auth = inject(Auth);
  private gen = 0;
  readonly me = signal<{ email: string | null; owner: boolean; authEnabled: boolean }>({ email: null, owner: true, authEnabled: false });

  constructor() {
    // carica i dati quando c'è un utente (o il login è spento), li svuota all'uscita
    effect(() => {
      const ready = this.auth.ready();
      const who = this.auth.identity();
      untracked(() => {
        if (!ready) return;
        if (who) void this.init();
        else this.reset();
      });
    });
    effect(() => {
      const p = this.portfolio();
      if (!this.loaded()) return;
      clearTimeout(this.snapTimer);
      this.snapTimer = setTimeout(() => this.saveSnapshot(p), 2500);
    });
  }

  private async init() {
    const gen = ++this.gen;
    this.loaded.set(false);
    for (;;) {
      try {
        await this.reload();
        if (gen !== this.gen) return;
        this.loaded.set(true);
        this.offline.set(false);
        return;
      } catch {
        if (gen !== this.gen || (this.auth.enabled() && !this.auth.session())) return;
        this.offline.set(true);
        await new Promise((r) => setTimeout(r, 2000));
        if (gen !== this.gen) return;
      }
    }
  }

  private reset() {
    this.gen++;
    this.loaded.set(false);
    this.offline.set(false);
    this.catalog.set([]);
    this.collection.set({});
    this.wishlist.set({});
    this.holdings.set({});
    this.snapshots.set([]);
    this.decks.set([]);
  }

  async logout() {
    await this.auth.signOut();
  }

  async reload() {
    const [cat, col, wish, hold, snaps, decks, meta, prices, me] = await Promise.all([
      call<RawCard[]>('catalog'),
      call<Record<string, number>>('collection'),
      call<Record<string, number>>('wishlist').catch(() => ({}) as Record<string, number>),
      call<Record<string, Holding>>('holdings').catch(() => ({}) as Record<string, Holding>),
      call<Snapshot[]>('snapshots').catch(() => [] as Snapshot[]),
      call<Deck[]>('decks'),
      call<{ count: number; updatedAt: string | null }>('meta'),
      call<{ updatedAt: string | null; currency: string; prices: Record<string, number> }>('prices'),
      call<{ email: string | null; owner: boolean; authEnabled: boolean }>('me'),
    ]);
    this.me.set(me);
    this.ct.set(prices);
    this.meta.set(meta);
    this.catalog.set(cat);
    this.collection.set(col);
    this.wishlist.set(wish);
    this.holdings.set(hold);
    this.snapshots.set(snaps);
    this.decks.set(decks);
    await this.ensureHoldings();
  }

  async saveDeck(d: Deck) {
    const list = this.decks();
    this.decks.set(list.some((x) => x.id === d.id) ? list.map((x) => (x.id === d.id ? d : x)) : [...list, d]);
    await call<void>(`decks/${encodeURIComponent(d.id)}`, json('PUT', d));
  }

  statsMeta(q: { time: string; rank: string; type: string; region: string }, refresh = false) {
    const p = new URLSearchParams({ ...q, ...(refresh ? { refresh: '1' } : {}) });
    return call<Cached<MetaRow[]>>(`stats/meta?${p}`);
  }

  statsDeck(id: number, refresh = false) {
    return call<Cached<DeckStats>>(`stats/deck/${id}${refresh ? '?refresh=1' : ''}`);
  }

  /** scarica la lista di un torneo e la salva come mazzo (formato NxCODICE) */
  async importStatsList(listId: number, label: string): Promise<Deck> {
    const l = (await call<Cached<ListData>>(`stats/list/${listId}`)).data;
    const d: Deck = { id: crypto.randomUUID(), name: label || l.name, list: l.text };
    await this.saveDeck(d);
    return d;
  }

  topMeta(set: string, size: string, refresh = false) {
    const p = new URLSearchParams({ set, size, ...(refresh ? { refresh: '1' } : {}) });
    return call<TopMeta>(`top/meta?${p}`);
  }

  topDecks(set: string, size: string, leader: string) {
    return call<TopDetail>(`top/decks?${new URLSearchParams({ set, size, leader })}`);
  }

  async importTopList(text: string, label: string): Promise<Deck> {
    const d: Deck = { id: crypto.randomUUID(), name: label, list: text };
    await this.saveDeck(d);
    return d;
  }

  async deleteDeck(id: string) {
    this.decks.set(this.decks().filter((d) => d.id !== id));
    await call<void>(`decks/${encodeURIComponent(id)}`, { method: 'DELETE' });
  }

  parseDeck(text: string): DeckLine[] {
    const order: string[] = [];
    const qty = new Map<string, number>();
    for (const line of text.split(/\r?\n/)) {
      const m = line.match(/^\s*(\d+)\s*[xX×]?\s*([A-Za-z]+\d*-\d+)/);
      if (!m) continue;
      const code = m[2].toUpperCase();
      if (!qty.has(code)) order.push(code);
      qty.set(code, (qty.get(code) ?? 0) + parseInt(m[1], 10));
    }
    return order.map((code) => ({ code, qty: qty.get(code)! }));
  }

  compare(text: string): { rows: CompareRow[]; need: number; have: number; missing: number; cost: number } {
    const owned = this.ownedByCode();
    const prices = this.priceByCode();
    const names = this.nameByCode();
    const rows = this.parseDeck(text).map(({ code, qty }) => {
      const have = owned.get(code) ?? 0;
      return {
        code,
        name: names.get(code) ?? '',
        need: qty,
        owned: have,
        missing: Math.max(0, qty - have),
        known: names.has(code),
        price: prices.get(code) ?? 0,
      };
    });
    const need = rows.reduce((a, r) => a + r.need, 0);
    const missing = rows.reduce((a, r) => a + r.missing, 0);
    const cost = rows.reduce((a, r) => a + r.missing * r.price, 0);
    return { rows, need, have: need - missing, missing, cost };
  }

  readonly sets = computed<CardSet[]>(() => {
    const bySet = new Map<string, { name: string; cards: Map<string, Card> }>();
    const rows = this.catalog();
    const { keyOf, nameOf } = releaseKeyer(rows);
    for (const r of rows) {
      if (!r.card_set_id || !r.card_image_id) continue;
      const key = keyOf(r);
      let s = bySet.get(key);
      if (!s) bySet.set(key, (s = { name: nameOf(key), cards: new Map() }));
      let c = s.cards.get(r.card_set_id);
      if (!c) {
        s.cards.set(
          r.card_set_id,
          (c = {
            code: r.card_set_id,
            name: (r.card_name ?? '').replace(/\s*\((Parallel|Alternate Art|Alt Art|Promo)[^)]*\)\s*$/i, ''),
            type: r.card_type ?? '',
            color: r.card_color ?? '',
            cost: '',
            power: '',
            counter: '',
            attribute: '',
            subTypes: '',
            versions: [],
          }),
        );
      }
      c.cost ||= r.card_cost ?? '';
      c.power ||= r.card_power ?? '';
      c.counter ||= r.counter_amount ?? '';
      c.attribute ||= r.attribute ?? '';
      c.subTypes ||= r.sub_types ?? '';
      if (!c.versions.some((v) => v.imageId === r.card_image_id)) {
        c.versions.push({
          imageId: r.card_image_id,
          label: versionLabel(r.card_image_id, r.card_name ?? ''),
          rarity: r.rarity ?? '',
          image: r.card_image ?? '',
          price: this.priceOf(r.card_image_id, r.market_price),
          est: this.priceEst(r.card_image_id),
        });
      }
    }
    return [...bySet.entries()]
      .map(([key, s]) => {
        const cards = [...s.cards.values()].sort((a, b) => natural(a.code, b.code));
        cards.forEach((c) => c.versions.sort((a, b) => natural(a.imageId, b.imageId)));
        return {
          key,
          label: key.replace(/^([A-Z]+)(\d+)$/, '$1-$2'),
          name: s.name,
          cards,
        };
      })
      .sort((a, b) => prefixRank(a.key) - prefixRank(b.key) || natural(a.key, b.key));
  });

  qty(imageId: string): number {
    return this.collection()[imageId] ?? 0;
  }

  today(): string {
    return new Date().toLocaleDateString('sv-SE');
  }

  setHolding(imageId: string, h: Holding) {
    this.holdings.set({ ...this.holdings(), [imageId]: h });
    call<void>(`holdings/${encodeURIComponent(imageId)}`, json('PUT', h)).catch(() => {});
  }

  private dropHolding(imageId: string) {
    const next = { ...this.holdings() };
    delete next[imageId];
    this.holdings.set(next);
    call<void>(`holdings/${encodeURIComponent(imageId)}`, json('PUT', { buy: 0, since: '', remove: true })).catch(() => {});
  }

  /** alle carte già possedute senza voce assegna la data di oggi e prezzo di acquisto 0 (da specificare a mano) */
  private async ensureHoldings() {
    const idx = this.versionIndex();
    const have = this.holdings();
    const add: Record<string, Holding> = {};
    for (const id of Object.keys(this.collection()))
      if (!have[id] && idx.has(id)) add[id] = { buy: 0, since: this.today() };
    if (Object.keys(add).length === 0) return;
    this.holdings.set({ ...have, ...add });
    await call<void>('holdings/bulk', json('POST', add)).catch(() => {});
  }

  readonly portfolio = computed(() => {
    const idx = this.versionIndex();
    const hold = this.holdings();
    const rows: PortfolioRow[] = [];
    let value = 0;
    let cost = 0;
    let copies = 0;
    for (const [id, qty] of Object.entries(this.collection())) {
      const v = idx.get(id);
      if (!v || qty <= 0) continue;
      const h = hold[id];
      const buy = h?.buy ?? 0;
      value += v.price * qty;
      cost += buy * qty;
      copies += qty;
      rows.push({ ...v, qty, buy, since: h?.since ?? '', est: v.est, now: v.price, gain: (v.price - buy) * qty });
    }
    return { value, cost, copies, rows };
  });

  private async saveSnapshot(p: { value: number; cost: number; copies: number }) {
    if (p.copies === 0) return;
    const date = this.today();
    const snap: Snapshot = {
      date,
      value: Math.round(p.value * 100) / 100,
      cost: Math.round(p.cost * 100) / 100,
      copies: p.copies,
      currency: this.ctActive() ? 'EUR' : 'USD',
    };
    const last = this.snapshots().find((x) => x.date === date);
    if (last && last.value === snap.value && last.cost === snap.cost && last.copies === snap.copies && last.currency === snap.currency) return;
    this.snapshots.set([...this.snapshots().filter((x) => x.date !== date), snap].sort((a, b) => a.date.localeCompare(b.date)));
    await call<void>(`snapshots/${date}`, json('PUT', snap)).catch(() => {});
  }

  setQty(imageId: string, q: number) {
    const prev = this.qty(imageId);
    if (prev === 0 && q > 0 && !this.holdings()[imageId])
      this.setHolding(imageId, { buy: 0, since: this.today() });
    if (q <= 0 && this.holdings()[imageId]) this.dropHolding(imageId);
    const next = { ...this.collection() };
    if (q <= 0) delete next[imageId];
    else next[imageId] = q;
    this.collection.set(next);
    call<void>(`collection/${encodeURIComponent(imageId)}`, json('PUT', { qty: q })).catch(() => {});
  }

  wanted(imageId: string): number {
    return this.wishlist()[imageId] ?? 0;
  }

  setWanted(imageId: string, q: number) {
    const next = { ...this.wishlist() };
    if (q <= 0) delete next[imageId];
    else next[imageId] = q;
    this.wishlist.set(next);
    call<void>(`wishlist/${encodeURIComponent(imageId)}`, json('PUT', { qty: q })).catch(() => {});
  }

  setKeep(n: number) {
    const v = Math.min(10, Math.max(0, Math.round(n) || 0));
    this.keep.set(v);
    localStorage.setItem('optcg.keep', String(v));
  }

  /** ogni versione del catalogo con carta e set di appartenenza */
  readonly versionIndex = computed(() => {
    const m = new Map<string, VersionRef>();
    for (const s of this.sets())
      for (const c of s.cards)
        for (const v of c.versions) m.set(v.imageId, { imageId: v.imageId, code: c.code, name: c.name, label: v.label, rarity: v.rarity, image: v.image, price: v.price, est: !!v.est, setKey: s.key });
    return m;
  });

  async copyText(text: string): Promise<void> {
    await navigator.clipboard.writeText(text);
  }

  setValue(set: CardSet) {
    const col = this.collection();
    let owned = 0;
    let total = 0;
    for (const c of set.cards) {
      for (const v of c.versions) {
        total += v.price;
        owned += v.price * (col[v.imageId] ?? 0);
      }
    }
    return { owned, total };
  }

  setProgress(set: CardSet) {
    let owned = 0;
    let total = 0;
    for (const c of set.cards) {
      for (const v of c.versions) {
        total++;
        if (this.qty(v.imageId) > 0) owned++;
      }
    }
    return { owned, total };
  }

  async importFromApi() {
    const r = await call<{ count: number; counts: Record<string, number>; errors: string[] }>('catalog/import', { method: 'POST' });
    await this.reload();
    return r;
  }

  async syncCardTrader() {
    const r = await call<{ matched: number; blueprints: number; noCode: number }>('prices/cardtrader', { method: 'POST' });
    await this.reload();
    return r;
  }

  async importFromFiles(files: FileList): Promise<number> {
    const all: RawCard[] = [];
    for (const f of Array.from(files)) {
      const data = JSON.parse(await f.text());
      if (Array.isArray(data)) all.push(...data);
    }
    const r = await call<{ count: number }>('catalog/import-json', json('POST', all));
    await this.reload();
    return r.count;
  }

  exportCollection(): string {
    return JSON.stringify(this.collection(), null, 2);
  }

  async importCollection(file: File) {
    const data = JSON.parse(await file.text()) as Record<string, number>;
    const clean: Record<string, number> = {};
    for (const [k, v] of Object.entries(data)) if (Number.isInteger(v) && v > 0) clean[k] = v;
    await call<void>('collection/import', json('POST', clean));
    this.collection.set(clean);
  }
}
