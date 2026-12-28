import { Component, HostListener, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { TopDetail, TopMeta, TopRow } from '../../core/models';
import { CardView } from '../../core/card-view';
import { Store } from '../../core/store';
import { isLeaderCode, mergeRows } from '../../core/tiers';
import { COLORS } from '../../core/catalog.utils';
import { MultiSelect } from '../../shared/multi-select/multi-select';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';

@Component({
  selector: 'app-top',
  imports: [MultiSelect, TPipe],
  templateUrl: './top.html',
  styleUrl: './top.css',
})
export class Top {
  private readonly i18n = inject(I18n);
  private readonly router = inject(Router);

  readonly set = signal('');
  readonly size = signal('all');
  readonly data = signal<TopMeta | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');

  readonly selected = signal<TopRow | null>(null);
  readonly detail = signal<TopDetail | null>(null);
  readonly detailLoading = signal(false);

  /** senza la voce "Other" (leader non identificati): non ha liste da mostrare */
  readonly allRows = computed(() => mergeRows(this.data()?.rows ?? []).filter((r) => isLeaderCode(r.code) && (r.decks ?? 1) > 0 && !this.store.nonLeaderCodes().has(r.code.trim())));

  // filtri: colore (uno o più, basta che il leader ne abbia uno) e leader (nome o codice)
  readonly colorOptions = COLORS.map((c) => c.charAt(0).toUpperCase() + c.slice(1));
  readonly fColor = signal<string[]>([]);
  readonly fLeader = signal('');
  readonly rows = computed(() => {
    const colors = this.fColor().map((c) => c.toLowerCase());
    const q = this.fLeader().trim().toLowerCase();
    return this.allRows().filter(
      (r) =>
        (!colors.length || r.colors.some((c) => colors.includes(c.toLowerCase()))) &&
        (!q || r.code.toLowerCase().includes(q) || this.name(r.code).toLowerCase().includes(q)),
    );
  });
  readonly filtered = computed(() => this.fColor().length > 0 || this.fLeader().trim() !== '');
  readonly maxShare = computed(() => Math.max(1, ...this.rows().map((r) => r.share)));

  /** leader da aprire appena arrivano i dati (link dalla tier list: /top?set=OP18&size=all&leader=OP09-042) */
  private pendingLeader = '';

  readonly view = inject(CardView);

  constructor(readonly store: Store) {
    const q = new URLSearchParams(location.search);
    this.set.set(q.get('set') ?? '');
    if (['all', 'large', 'small'].includes(q.get('size') ?? '')) this.size.set(q.get('size')!);
    this.pendingLeader = q.get('leader') ?? '';
    this.load();
  }

  async load(refresh = false) {
    this.loading.set(true);
    this.error.set('');
    try {
      const d = await this.store.topMeta(this.set(), this.size(), refresh);
      this.data.set(d);
      this.set.set(d.set);
      if (this.pendingLeader) {
        const r = d.rows.find((x) => x.code === this.pendingLeader);
        this.pendingLeader = '';
        if (r) this.open(r);
      }
      const sel = this.selected();
      if (sel) {
        const again = d.rows.find((r) => r.code === sel.code);
        if (again) this.selected.set(again);
        else this.close();
      }
    } catch (e) {
      this.error.set((e as Error).message);
    } finally {
      this.loading.set(false);
    }
  }

  change(field: 'set' | 'size', ev: Event) {
    this[field].set((ev.target as HTMLSelectElement).value);
    this.close();
    this.load();
  }

  async open(r: TopRow) {
    this.selected.set(r);
    this.detail.set(null);
    this.detailLoading.set(true);
    try {
      this.detail.set(await this.store.topDecks(this.set(), this.size(), r.code));
    } catch (e) {
      this.store.notify((e as Error).message, 'err');
    } finally {
      this.detailLoading.set(false);
    }
  }

  close() {
    this.selected.set(null);
    this.detail.set(null);
  }

  readonly deck = signal<{ title: string; sub: string; text: string; who: string; place: number; price: number; cards: { code: string; qty: number; leader: boolean }[] } | null>(null);

  /** apre la lista di un mazzo con le immagini delle carte (leader per primo) */
  openDeck(r: TopDetail['results'][number]) {
    const type = this.store.typeByCode();
    const cards = this.store
      .parseDeck(r.text)
      .map((l) => ({ code: l.code, qty: l.qty, leader: /leader/i.test(type.get(l.code) ?? '') }))
      .sort((a, b) => Number(b.leader) - Number(a.leader) || a.code.localeCompare(b.code, undefined, { numeric: true }));
    const leader = this.selected()?.code ?? '';
    this.deck.set({
      title: `${this.name(leader)} – ${r.player}${r.place ? ` (#${r.place})` : ''}`,
      sub: [r.tournament, r.date].filter(Boolean).join(' · '),
      text: r.text,
      who: r.player,
      place: r.place,
      price: cards.reduce((a, c) => a + c.qty * (this.store.priceByCode().get(c.code) ?? 0), 0),
      cards,
    });
  }

  @HostListener('document:keydown.escape')
  closeDeck() {
    this.deck.set(null);
    this.store.hidePreview();
  }

  async saveDeck() {
    const d = this.deck();
    if (!d) return;
    this.deck.set(null);
    this.store.hidePreview();
    await this.importList(d.text, d.who, d.place);
  }

  async importList(text: string, who: string, place: number) {
    if (this.store.needsLogin()) return;
    const label = `${this.name(this.selected()!.code)} – ${who}${place ? ` (#${place})` : ''}`;
    const d = await this.store.importTopList(text, label);
    this.store.focusDeck.set(d.id);
    this.router.navigateByUrl('/decks');
  }

  name(code: string): string {
    return this.store.nameByCode().get(code) ?? code;
  }

  image(code: string): string {
    return this.store.imageByCode().get(code) ?? '';
  }

  have(code: string): number {
    return this.store.ownedByCode().get(code) ?? 0;
  }

  when(): string {
    const f = this.data()?.fetchedAt;
    return f ? new Date(f).toLocaleString(this.i18n.locale(), { dateStyle: 'short', timeStyle: 'short' }) : '';
  }

  dot(c: string): string {
    return (
      { Red: '#e8453c', Blue: '#2f7fe0', Green: '#34c273', Purple: '#a855f7', Black: '#222', Yellow: '#f5d442' } as Record<string, string>
    )[c] ?? '#888';
  }
}
