import { Component, computed, inject, signal } from '@angular/core';
import { callBlob } from '../../core/api';
import { DeckImageCard, imageFileName, renderDeckImage } from '../../core/deck-image';
import { SITE } from '../../core/site';
import { Deck, TopDetail } from '../../core/models';
import { CardView } from '../../core/card-view';
import { Store } from '../../core/store';
import { BANNED, BANNED_PAIRS, RULES_DATE, UNLIMITED, copyLimit } from '../../core/rules';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';

@Component({
  selector: 'app-decks',
  imports: [TPipe],
  templateUrl: './decks.html',
  styleUrl: './decks.css',
})
export class Decks {
  private readonly i18n = inject(I18n);
  readonly selectedId = signal<string | null>(null);
  readonly name = signal('');
  readonly list = signal('');
  readonly editing = signal(false);
  readonly showCompare = signal(false);
  readonly onlyMissing = signal(false);
  readonly confirmDelete = signal(false);

  readonly view = inject(CardView);

  constructor(readonly store: Store) {
    const id = store.focusDeck();
    const d = id ? store.decks().find((x) => x.id === id) : null;
    if (d) {
      this.select(d);
      store.focusDeck.set(null);
    }
  }

  readonly selected = computed(() => this.store.decks().find((d) => d.id === this.selectedId()) ?? null);
  readonly dirty = computed(() => {
    const d = this.selected();
    return !!d && (d.name !== this.name() || d.list !== this.list());
  });
  readonly cardCount = computed(() => this.store.parseDeck(this.list()).reduce((a, c) => a + c.qty, 0));
  readonly result = computed(() => this.store.compare(this.list()));
  readonly total = computed(() => this.result().rows.reduce((a, r) => a + r.need * r.price, 0));
  readonly rows = computed(() =>
    this.onlyMissing() ? this.result().rows.filter((r) => r.missing > 0) : this.result().rows,
  );

  // --- modifica con carte ---
  readonly q = signal('');
  readonly found = computed(() => {
    const q = this.q().trim().toLowerCase();
    if (q.length < 2) return [];
    const img = this.store.imageByCode();
    const type = this.store.typeByCode();
    const out: { code: string; name: string; image: string; type: string }[] = [];
    for (const [code, name] of this.store.nameByCode()) {
      if (code.toLowerCase().includes(q) || name.toLowerCase().includes(q))
        out.push({ code, name, image: img.get(code) ?? '', type: type.get(code) ?? '' });
      if (out.length >= 30) break;
    }
    return out;
  });

  adjust(code: string, delta: number) {
    const lines = this.store.parseDeck(this.list());
    const l = lines.find((x) => x.code === code);
    if (l) l.qty += delta;
    else if (delta > 0) lines.push({ code, qty: delta });
    this.list.set(
      lines
        .filter((x) => x.qty > 0)
        .map((x) => `${x.qty}x${x.code}`)
        .join('\n'),
    );
  }

  qtyOf(code: string): number {
    return this.store.parseDeck(this.list()).find((x) => x.code === code)?.qty ?? 0;
  }

  onSearch(ev: Event) {
    this.q.set((ev.target as HTMLInputElement).value);
  }

  // --- regole ufficiali ---
  readonly rulesDate = RULES_DATE;
  readonly limit = copyLimit;
  isBanned(code: string): boolean {
    return code in BANNED;
  }
  isUnlimited(code: string): boolean {
    return UNLIMITED.has(code);
  }

  readonly issues = computed(() => {
    const lines = this.store.parseDeck(this.list());
    const qty = new Map(lines.map((l) => [l.code, l.qty]));
    const name = (c: string) => this.store.nameByCode().get(c) ?? BANNED[c] ?? '';
    const out: string[] = [];
    for (const l of lines) {
      if (this.isBanned(l.code)) out.push(this.i18n.t('{card} è bandita', { card: `${l.code} ${BANNED[l.code]}` }));
      else if (l.qty > copyLimit(l.code)) out.push(this.i18n.t('{card}: {qty} copie, massimo {max}', { card: `${l.code} ${name(l.code)}`, qty: l.qty, max: copyLimit(l.code) }));
    }
    for (const [a, b] of BANNED_PAIRS)
      if (qty.has(a) && qty.has(b)) out.push(this.i18n.t('{a} e {b} non possono stare insieme (coppia bandita)', { a: `${a} ${name(a)}`, b: `${b} ${name(b)}` }));
    return out;
  });

  // --- carte consigliate (dai mazzi top con lo stesso leader) ---
  readonly recOpen = signal(false);
  readonly recLoading = signal(false);
  readonly recData = signal<TopDetail | null>(null);
  readonly recLeader = signal('');

  readonly recs = computed(() => {
    const d = this.recData();
    if (!d) return [];
    const have = new Map(this.store.parseDeck(this.list()).map((l) => [l.code, l.qty]));
    const type = this.store.typeByCode();
    return d.core
      .filter((c) => !this.isBanned(c.code) && !/leader/i.test(type.get(c.code) ?? '') && (have.get(c.code) ?? 0) < Math.min(c.qty, copyLimit(c.code)))
      .map((c) => ({ ...c, pct: Math.round(c.pct * 10) / 10, add: Math.min(c.qty, copyLimit(c.code)) - (have.get(c.code) ?? 0) }))
      .slice(0, 12);
  });

  async toggleRecs() {
    if (this.recOpen()) return this.recOpen.set(false);
    this.recOpen.set(true);
    const leader = this.leaderCode();
    if (!leader || (leader === this.recLeader() && this.recData())) return;
    this.recLoading.set(true);
    this.recData.set(null);
    try {
      this.recData.set(await this.store.topDecks('', 'all', leader));
      this.recLeader.set(leader);
    } catch {
      this.recData.set(null);
    } finally {
      this.recLoading.set(false);
    }
  }

  // --- immagine del mazzo da condividere ---
  readonly imaging = signal(false);

  async shareImage() {
    if (this.imaging()) return;
    const lines = this.store.parseDeck(this.list());
    if (!lines.length) return;
    this.imaging.set(true);
    try {
      const raw = this.store.catalog();
      const cards: DeckImageCard[] = lines.map((l) => {
        const r = raw.find((x) => x.card_image_id === l.code) ?? raw.find((x) => x.card_set_id === l.code);
        return { code: l.code, qty: l.qty, type: r?.card_type ?? '', cost: parseInt(r?.card_cost ?? '', 10) || 0, imageId: r?.card_image_id ?? l.code };
      });
      const leader = cards.find((c) => c.type.toLowerCase() === 'leader');
      const leaderName = leader ? (raw.find((x) => x.card_image_id === leader.imageId)?.card_name ?? '') : '';
      const total = cards.reduce((a, c) => a + c.qty, 0);
      const blob = await renderDeckImage({
        title: this.name().trim() || 'Mazzo',
        subtitle: `${leader ? `${leader.code} ${leaderName} · ` : ''}${this.i18n.t('mazzo: {n} carte', { n: total })}`,
        site: `${SITE.name} · ${new URL(SITE.url).hostname}`,
        cards,
        load: async (imageId) => {
          try {
            return await createImageBitmap(await callBlob(`card-image/${encodeURIComponent(imageId)}`));
          } catch {
            return null;
          }
        },
      });
      const file = new File([blob], imageFileName(this.name()), { type: 'image/jpeg' });
      if (navigator.canShare?.({ files: [file] })) {
        try {
          await navigator.share({ files: [file], title: this.name() });
          return;
        } catch (e) {
          if ((e as Error).name === 'AbortError') return;
        }
      }
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = file.name;
      a.click();
      URL.revokeObjectURL(a.href);
    } catch {
      this.store.notify(this.i18n.t('Immagine non creata.'), 'err');
    } finally {
      this.imaging.set(false);
    }
  }

  // --- stampa proxy ---
  printProxies() {
    const imgs: string[] = [];
    for (const l of this.store.parseDeck(this.list())) {
      const src = this.image(l.code);
      const code = esc(l.code);
      const url = src && /^https?:\/\//i.test(src) ? esc(encodeURI(src)) : '';
      for (let i = 0; i < Math.min(l.qty, 99); i++) imgs.push(url ? `<img src="${url}" alt="${code}" referrerpolicy="no-referrer">` : `<div class="ph">${code}</div>`);
    }
    const w = window.open('', '_blank');
    if (!w) {
      this.store.notify(this.i18n.t('Il browser ha bloccato la finestra di stampa: consenti i popup per questo sito.'), 'err');
      return;
    }
    w.opener = null;
    const title = esc(this.name().trim() || 'Mazzo');
    w.document.write(`<!doctype html><html><head><meta charset="utf-8"><title>Proxy - ${title}</title><style>
      @page { size: A4; margin: 10mm 7mm; }
      body { margin: 0; }
      .sheet { display: grid; grid-template-columns: repeat(3, 63mm); justify-content: center; }
      img, .ph { width: 63mm; height: 88mm; box-sizing: border-box; display: block; outline: .2mm dashed #999; outline-offset: -.1mm; object-fit: cover; }
      .ph { display: grid; place-items: center; font: 14px sans-serif; }
      .sheet > :nth-child(9n) { break-after: page; }
      @media screen { body { background: #eee; } .sheet { gap: 2mm; padding: 8mm 0; } }
    </style></head><body><div class="sheet">${imgs.join('')}</div></body></html>`);
    w.document.close();
    const go = () => w.print();
    const pending = [...w.document.images].filter((i) => !i.complete);
    if (pending.length === 0) setTimeout(go, 300);
    else {
      let n = pending.length;
      const done = () => --n === 0 && setTimeout(go, 300);
      pending.forEach((i) => (i.onload = i.onerror = done));
    }
  }

  // --- wishlist ---
  starred(code: string): boolean {
    const id = this.store.baseImageByCode().get(code);
    return !!id && this.store.wanted(id) > 0;
  }

  toggleStar(code: string) {
    const id = this.store.baseImageByCode().get(code);
    if (id) this.store.setWanted(id, this.store.wanted(id) ? 0 : 1);
  }

  // --- mano di prova ---
  readonly handOpen = signal(false);
  readonly hand = signal<string[]>([]);
  readonly pool = signal<string[]>([]);
  readonly mulliganUsed = signal(false);

  private fullPool(): string[] {
    const type = this.store.typeByCode();
    const out: string[] = [];
    for (const l of this.store.parseDeck(this.list())) {
      if (/leader|don/i.test(type.get(l.code) ?? '')) continue;
      for (let i = 0; i < l.qty; i++) out.push(l.code);
    }
    return out;
  }

  private deal() {
    const p = this.fullPool();
    for (let i = p.length - 1; i > 0; i--) {
      const j = Math.floor(Math.random() * (i + 1));
      [p[i], p[j]] = [p[j], p[i]];
    }
    this.hand.set(p.splice(0, 5));
    this.pool.set(p);
  }

  startHand() {
    this.mulliganUsed.set(false);
    this.deal();
    this.handOpen.set(true);
  }

  mulligan() {
    if (this.mulliganUsed()) return;
    this.mulliganUsed.set(true);
    this.deal();
  }

  draw() {
    const p = [...this.pool()];
    const c = p.shift();
    if (!c) return;
    this.pool.set(p);
    this.hand.set([...this.hand(), c]);
  }

  leaderCode(): string {
    const type = this.store.typeByCode();
    return this.store.parseDeck(this.list()).find((l) => /leader/i.test(type.get(l.code) ?? ''))?.code ?? '';
  }

  select(d: Deck) {
    this.handOpen.set(false);
    this.recOpen.set(false);
    this.recData.set(null);
    this.recLeader.set('');
    this.q.set('');
    this.selectedId.set(d.id);
    this.name.set(d.name);
    this.list.set(d.list);
    this.editing.set(d.list.trim() === '');
    this.showCompare.set(false);
    this.confirmDelete.set(false);
  }

  private async create(name: string, list: string) {
    const d: Deck = { id: crypto.randomUUID(), name, list };
    await this.store.saveDeck(d);
    this.select(d);
  }

  newDeck() {
    return this.create(this.i18n.t('Nuovo mazzo'), '');
  }

  async save() {
    const id = this.selectedId();
    if (!id) return;
    await this.store.saveDeck({ id, name: this.name().trim() || this.i18n.t('Senza nome'), list: this.list() });
    this.store.notify(this.i18n.t('Mazzo salvato.'));
    if (this.list().trim()) this.editing.set(false);
  }

  cancel() {
    const d = this.selected();
    if (!d) return;
    this.name.set(d.name);
    this.list.set(d.list);
    this.editing.set(d.list.trim() === '');
  }

  image(code: string): string {
    return this.store.imageByCode().get(code) ?? '';
  }

  async remove() {
    const id = this.selectedId();
    if (!id) return;
    if (!this.confirmDelete()) {
      this.confirmDelete.set(true);
      return;
    }
    await this.store.deleteDeck(id);
    this.selectedId.set(null);
    this.confirmDelete.set(false);
  }

  cardsOf(list: string): number {
    return this.store.parseDeck(list).reduce((a, c) => a + c.qty, 0);
  }

  cover(list: string): string {
    const lines = this.store.parseDeck(list);
    const type = this.store.typeByCode();
    const code = (lines.find((l) => /leader/i.test(type.get(l.code) ?? '')) ?? lines[0])?.code;
    const url = code ? this.store.imageByCode().get(code) : undefined;
    return url ? `url("${encodeURI(url)}")` : 'none';
  }

  private text(): string {
    return this.store
      .parseDeck(this.list())
      .map((l) => `${l.qty}x${l.code}`)
      .join('\n');
  }

  exportTxt() {
    const blob = new Blob([this.text() + '\n'], { type: 'text/plain' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `${this.name().trim() || 'mazzo'}.txt`;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  async copy(text: string, what: 'Mazzo copiato negli appunti.' | 'Elenco mancanti copiato negli appunti.') {
    try {
      await navigator.clipboard.writeText(text);
      this.store.notify(this.i18n.t(what));
    } catch {
      this.store.notify(this.i18n.t('Copia non riuscita.'), 'err');
    }
  }

  copyDeck() {
    return this.copy(this.text(), 'Mazzo copiato negli appunti.');
  }

  copyMissing() {
    const t = this.result()
      .rows.filter((r) => r.missing > 0)
      .map((r) => `${r.missing}x${r.code}`)
      .join('\n');
    return this.copy(t, 'Elenco mancanti copiato negli appunti.');
  }

  onName(ev: Event) {
    this.name.set((ev.target as HTMLInputElement).value);
  }

  onList(ev: Event) {
    this.list.set((ev.target as HTMLTextAreaElement).value);
  }
}

/** escape per il testo inserito nella finestra di stampa */
function esc(v: string): string {
  return v.replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!);
}
