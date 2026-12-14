import { Component, computed, output, signal } from '@angular/core';
import { DeckStats, MetaRow, Store } from './store';

@Component({
  selector: 'app-stats',
  templateUrl: './stats.html',
  styleUrl: './stats.css',
})
export class Stats {
  readonly opened = output<void>();

  readonly time = signal('');
  readonly rank = signal('points');
  readonly type = signal('');
  readonly region = signal('');
  readonly rows = signal<MetaRow[]>([]);
  readonly fetchedAt = signal('');
  readonly loading = signal(false);
  readonly error = signal('');

  readonly selected = signal<MetaRow | null>(null);
  readonly detail = signal<DeckStats | null>(null);
  readonly detailLoading = signal(false);
  readonly importing = signal<number | null>(null);
  readonly msg = signal('');

  constructor(readonly store: Store) {
    this.load();
  }

  readonly maxShare = computed(() => Math.max(1, ...this.rows().map((r) => r.share)));
  readonly groups = computed(() => {
    const d = this.detail();
    if (!d) return [];
    const out: { tournament: string; items: DeckStats['results'] }[] = [];
    for (const r of d.results) {
      const g = out.find((x) => x.tournament === r.tournament);
      if (g) g.items.push(r);
      else out.push({ tournament: r.tournament, items: [r] });
    }
    return out.slice(0, 8);
  });

  async load(refresh = false) {
    this.loading.set(true);
    this.error.set('');
    try {
      const r = await this.store.statsMeta(
        { time: this.time(), rank: this.rank(), type: this.type(), region: this.region() },
        refresh,
      );
      this.rows.set(r.data);
      this.fetchedAt.set(r.fetchedAt);
      const sel = this.selected();
      if (sel && !r.data.some((x) => x.id === sel.id)) this.close();
    } catch (e) {
      this.error.set((e as Error).message);
    } finally {
      this.loading.set(false);
    }
  }

  set(field: 'time' | 'rank' | 'type' | 'region', ev: Event) {
    this[field].set((ev.target as HTMLSelectElement).value);
    this.load();
  }

  async open(row: MetaRow) {
    this.selected.set(row);
    this.detail.set(null);
    this.msg.set('');
    this.detailLoading.set(true);
    try {
      this.detail.set((await this.store.statsDeck(row.id)).data);
    } catch (e) {
      this.msg.set((e as Error).message);
    } finally {
      this.detailLoading.set(false);
    }
  }

  close() {
    this.selected.set(null);
    this.detail.set(null);
  }

  async importList(listId: number, who: string, place: string) {
    this.importing.set(listId);
    this.msg.set('');
    try {
      const name = `${this.selected()?.name ?? 'Mazzo'} – ${who} (${place})`;
      const d = await this.store.importStatsList(listId, name);
      this.store.focusDeck.set(d.id);
      this.opened.emit();
    } catch (e) {
      this.msg.set(`Import non riuscito: ${(e as Error).message}`);
    } finally {
      this.importing.set(null);
    }
  }

  image(code: string, fallback = ''): string {
    return this.store.imageByCode().get(code) ?? fallback;
  }

  have(code: string): number {
    return this.store.ownedByCode().get(code) ?? 0;
  }

  when(): string {
    const f = this.fetchedAt();
    return f ? new Date(f).toLocaleString('it-IT', { dateStyle: 'short', timeStyle: 'short' }) : '';
  }

  fmt(n: number): string {
    return n.toLocaleString('it-IT', { maximumFractionDigits: 1 });
  }
}
