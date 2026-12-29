import { cardTraderUrl } from './cardtrader';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Auth } from './auth';
import { call, json } from './api';
import { USD_EUR, natural, parseColors, prefixRank, releaseKeyer, rarityRank, versionLabel } from './catalog.utils';
import {
  Card, CardSet, CardUsage, CompareRow, Deck, DeckLine, Holding, Opening, PortfolioRow, PriceHistory, RawCard, Snapshot, TopDetail, TopMeta, Version, VersionRef,
} from './models';

/** rapporto dell'ultima sincronizzazione prezzi (solo amministratore) */
export interface PriceAudit { at?: string; issues?: string[]; noCode?: string[]; notInCatalog?: string[] }

@Injectable({ providedIn: 'root' })
export class Store {
  readonly catalog = signal<RawCard[]>([]);
  readonly collection = signal<Record<string, number>>({});
  readonly wishlist = signal<Record<string, number>>({});
  /** soglie di prezzo delle carte in wishlist (imageId → prezzo) */
  readonly alerts = signal<Record<string, number>>({});
  readonly holdings = signal<Record<string, Holding>>({});
  readonly snapshots = signal<Snapshot[]>([]);
  readonly keep = signal(Number(localStorage.getItem('optcg.keep')) || 4);
  readonly focusDeck = signal<string | null>(null);
  readonly decks = signal<Deck[]>([]);
  readonly openings = signal<Opening[]>([]);
  readonly ct = signal<{ updatedAt: string | null; currency: string; prices: Record<string, number>; blueprints?: Record<string, number> }>({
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

  /** link CardTrader (con affiliazione) per comprare la carta */
  buyUrl(imageId: string): string {
    return cardTraderUrl(this.ct().blueprints?.[imageId]);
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

  /** immagine alternativa (parallel / alt art) di ogni codice, se esiste: prima le _p1, _p2…, poi le altre varianti (non le promo _pr) */
  readonly altImageByCode = computed(() => {
    const m = new Map<string, { rank: number; id: string; image: string }>();
    for (const r of this.catalog()) {
      if (!r.card_image || r.card_image_id === r.card_set_id) continue;
      const rank = /_p\d+$/i.test(r.card_image_id) ? 0 : /_pr\d*$/i.test(r.card_image_id) ? 2 : 1;
      const cur = m.get(r.card_set_id);
      if (!cur || rank < cur.rank || (rank === cur.rank && r.card_image_id < cur.id)) m.set(r.card_set_id, { rank, id: r.card_image_id, image: r.card_image });
    }
    return new Map([...m].map(([k, v]) => [k, v.image]));
  });

  /** codici che il catalogo conosce solo come carte non Leader (es. un codice sbagliato nei dati dei tornei): non sono leader */
  readonly nonLeaderCodes = computed(() => {
    const leader = new Set<string>();
    const known = new Set<string>();
    for (const r of this.catalog()) {
      known.add(r.card_set_id);
      if ((r.card_type ?? '').toLowerCase() === 'leader') leader.add(r.card_set_id);
    }
    return new Set([...known].filter((c) => !leader.has(c)));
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
  /** senza account: niente prezzi né sezioni personali */
  readonly guest = computed(() => this.auth.isGuest());
  readonly me = signal<{ email: string | null; owner: boolean; authEnabled: boolean }>({ email: null, owner: true, authEnabled: false });

  constructor() {
    // carica i dati quando c'è un utente (o il login è spento), li svuota all'uscita
    effect(() => {
      const ready = this.auth.ready();
      const who = this.auth.identity();
      const guest = this.auth.isGuest();
      untracked(() => {
        if (!ready) return;
        if (who) void this.init(false);
        else {
          // senza account: via i dati personali di chi c'era prima, poi solo i dati condivisi
          this.reset();
          if (guest) void this.init(true);
        }
      });
    });
    effect(() => {
      const p = this.portfolio();
      if (!this.loaded()) return;
      clearTimeout(this.snapTimer);
      this.snapTimer = setTimeout(() => this.saveSnapshot(p), 2500);
    });
  }

  private async init(guest: boolean) {
    const gen = ++this.gen;
    this.loaded.set(false);
    for (;;) {
      try {
        await this.reload(guest);
        if (gen !== this.gen) return;
        this.loaded.set(true);
        this.offline.set(false);
        return;
      } catch {
        if (gen !== this.gen || (!guest && this.auth.enabled() && !this.auth.session())) return;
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
    this.alerts.set({});
    this.holdings.set({});
    this.snapshots.set([]);
    this.decks.set([]);
    this.openings.set([]);
  }

  async logout() {
    await this.auth.signOut();
  }

  /** elimina l'account (dati sul server e, se possibile, l'utente su Supabase) ed esce */
  async deleteAccount(): Promise<{ accountDeleted: boolean }> {
    const r = await call<{ dataDeleted: boolean; accountDeleted: boolean }>('me', { method: 'DELETE' });
    await this.auth.signOut();
    return r;
  }

  /** da ospite le modifiche non sono possibili: apre l'accesso e restituisce true */
  needsLogin(): boolean {
    if (!this.auth.isGuest()) return false;
    this.auth.openLogin('Accedi o registrati per salvare le modifiche.');
    return true;
  }

  async reload(guest = false) {
    if (guest) {
      const [cat, meta] = await Promise.all([
        call<RawCard[]>('catalog'),
        call<{ count: number; updatedAt: string | null }>('meta'),
      ]);
      this.me.set({ email: null, owner: false, authEnabled: false });
      this.meta.set(meta);
      this.catalog.set(cat);
      return;
    }
    const [cat, col, wish, alerts, hold, snaps, decks, ops, meta, prices, me] = await Promise.all([
      call<RawCard[]>('catalog'),
      call<Record<string, number>>('collection'),
      call<Record<string, number>>('wishlist').catch(() => ({}) as Record<string, number>),
      call<Record<string, number>>('alerts').catch(() => ({}) as Record<string, number>),
      call<Record<string, Holding>>('holdings').catch(() => ({}) as Record<string, Holding>),
      call<Snapshot[]>('snapshots').catch(() => [] as Snapshot[]),
      call<Deck[]>('decks'),
      call<Opening[]>('openings').catch(() => [] as Opening[]),
      call<{ count: number; updatedAt: string | null }>('meta'),
      call<{ updatedAt: string | null; currency: string; prices: Record<string, number>; blueprints?: Record<string, number> }>('prices'),
      call<{ email: string | null; owner: boolean; authEnabled: boolean }>('me'),
    ]);
    this.me.set(me);
    this.ct.set(prices);
    this.meta.set(meta);
    this.catalog.set(cat);
    this.collection.set(col);
    this.wishlist.set(wish);
    this.alerts.set(alerts);
    this.holdings.set(hold);
    this.snapshots.set(snaps);
    this.decks.set(decks);
    this.openings.set(ops);
    await this.ensureHoldings();
  }

  async saveDeck(d: Deck) {
    if (this.needsLogin()) return;
    const list = this.decks();
    this.decks.set(list.some((x) => x.id === d.id) ? list.map((x) => (x.id === d.id ? d : x)) : [...list, d]);
    await call<void>(`decks/${encodeURIComponent(d.id)}`, json('PUT', d));
  }

  async saveOpening(o: Opening) {
    if (this.needsLogin()) return;
    const list = this.openings();
    this.openings.set(list.some((x) => x.id === o.id) ? list.map((x) => (x.id === o.id ? o : x)) : [...list, o]);
    await call<void>(`openings/${encodeURIComponent(o.id)}`, json('PUT', o));
  }

  async deleteOpening(id: string) {
    if (this.needsLogin()) return;
    this.openings.set(this.openings().filter((o) => o.id !== id));
    await call<void>(`openings/${encodeURIComponent(id)}`, { method: 'DELETE' });
  }

  topMeta(set: string, size: string, refresh = false) {
    const p = new URLSearchParams({ set, size, ...(refresh ? { refresh: '1' } : {}) });
    return call<TopMeta>(`top/meta?${p}`);
  }

  cardUsage(code: string, set = '') {
    return call<CardUsage>(`top/card?${new URLSearchParams({ code, ...(set ? { set } : {}) })}`);
  }

  priceHistory(code: string) {
    return call<PriceHistory>(`prices/history?${new URLSearchParams({ code })}`);
  }

  priceChanges(days: number) {
    return call<{ days: number; since: Record<string, number> }>(`prices/changes?days=${days}`);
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
    if (this.needsLogin()) return;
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
    // tipo e colore stanno spesso solo su alcune versioni (le promo e le parallele li hanno vuoti): si cercano in tutto il catalogo per codice
    const base = new Map<string, { type: string; color: string }>();
    for (const r of rows) {
      if (!r.card_set_id) continue;
      const b = base.get(r.card_set_id) ?? base.set(r.card_set_id, { type: '', color: '' }).get(r.card_set_id)!;
      b.type ||= r.card_type ?? '';
      if (!b.color && parseColors(r.card_color).length) b.color = r.card_color ?? '';
    }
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
            type: base.get(r.card_set_id)?.type ?? '',
            color: base.get(r.card_set_id)?.color ?? '',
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
      .sort((a, b) => prefixRank(a.key) - prefixRank(b.key) || natural(b.key, a.key)); // dal più recente (es. OP18) a scendere
  });

  qty(imageId: string): number {
    return this.collection()[imageId] ?? 0;
  }

  today(): string {
    return new Date().toLocaleDateString('sv-SE');
  }

  setHolding(imageId: string, h: Holding) {
    if (this.needsLogin()) return;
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
    if (this.needsLogin()) return;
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
    if (this.needsLogin()) return;
    const next = { ...this.wishlist() };
    if (q <= 0) delete next[imageId];
    else next[imageId] = q;
    this.wishlist.set(next);
    call<void>(`wishlist/${encodeURIComponent(imageId)}`, json('PUT', { qty: q })).catch(() => {});
  }

  /** soglia di prezzo di una carta (0 = nessuna) */
  alertOf(imageId: string): number {
    return this.alerts()[imageId] ?? 0;
  }

  setAlert(imageId: string, price: number) {
    if (this.needsLogin()) return;
    const p = Number.isFinite(price) && price > 0 ? Math.round(price * 100) / 100 : 0;
    const next = { ...this.alerts() };
    if (p <= 0) delete next[imageId];
    else next[imageId] = p;
    this.alerts.set(next);
    call<void>(`alerts/${encodeURIComponent(imageId)}`, json('PUT', { price: p })).catch(() => {});
  }

  /** carte della wishlist il cui prezzo è sceso fino alla soglia o sotto */
  readonly alertHits = computed(() => {
    const idx = this.versionIndex();
    const al = this.alerts();
    return Object.keys(this.wishlist()).filter((id) => {
      const limit = al[id] ?? 0;
      const price = idx.get(id)?.price ?? 0;
      return limit > 0 && price > 0 && price <= limit;
    });
  });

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
    const r = await call<{ matched: number; blueprints: number; noCode: number; issues?: number }>('prices/cardtrader', { method: 'POST' });
    await this.reload();
    return r;
  }

  /** rapporto dell'ultima sincronizzazione CardTrader, scritto come testo da salvare o incollare */
  priceAudit() {
    return call<PriceAudit>('prices/audit');
  }

  async priceAuditText(): Promise<string> {
    const r = await this.priceAudit();
    const part = (title: string, l?: string[]) => `## ${title} (${l?.length ?? 0})\n${(l ?? []).join('\n')}`;
    return [`Sincronizzazione: ${r.at ?? '-'}`, part('Anomalie', r.issues), part('Blueprint senza codice', r.noCode), part('Codici non nel catalogo', r.notInCatalog)].join('\n\n');
  }

  /** scarica il rapporto dell'ultima sincronizzazione prezzi come file di testo */
  async downloadPriceAudit() {
    try {
      const url = URL.createObjectURL(new Blob([await this.priceAuditText()], { type: 'text/plain' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = 'anomalie-prezzi.txt';
      a.click();
      URL.revokeObjectURL(url);
    } catch (e) {
      this.notify((e as Error).message, 'err');
    }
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
    if (this.needsLogin()) return;
    const data = JSON.parse(await file.text()) as Record<string, number>;
    const clean: Record<string, number> = {};
    for (const [k, v] of Object.entries(data)) if (Number.isInteger(v) && v > 0) clean[k] = v;
    await call<void>('collection/import', json('POST', clean));
    this.collection.set(clean);
  }
}
