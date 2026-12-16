import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';
import { TopMeta } from '../../core/models';
import { Store } from '../../core/store';
import { MIN_PLAYERS, SPICY, THRESHOLDS, TIERS, Tier, TierEntry, rateTiers } from '../../core/tiers';

/** Pagina iniziale: tier list dei leader calcolata sui risultati dei tornei. */
@Component({
  selector: 'app-tier-list',
  imports: [TPipe],
  templateUrl: './tier-list.html',
  styleUrl: './tier-list.css',
})
export class TierList {
  private readonly i18n = inject(I18n);
  private readonly router = inject(Router);

  readonly set = signal('');
  readonly size = signal('all');
  readonly data = signal<TopMeta | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');

  readonly minPlayers = MIN_PLAYERS;
  readonly thresholds = THRESHOLDS;
  readonly spicy = SPICY;

  readonly entries = computed(() => rateTiers(this.data()?.rows ?? []));
  readonly tiers = computed(() =>
    TIERS.map((t) => ({ tier: t as Tier, items: this.entries().filter((e) => e.tier === t) })).filter((g) => g.items.length > 0),
  );
  readonly fewData = computed(() => this.entries().filter((e) => e.tier === null));

  constructor(readonly store: Store) {
    this.load();
  }

  async load(refresh = false) {
    this.loading.set(true);
    this.error.set('');
    try {
      const d = await this.store.topMeta(this.set(), this.size(), refresh);
      this.data.set(d);
      this.set.set(d.set);
    } catch (e) {
      this.error.set((e as Error).message);
    } finally {
      this.loading.set(false);
    }
  }

  change(field: 'set' | 'size', ev: Event) {
    this[field].set((ev.target as HTMLSelectElement).value);
    this.load();
  }

  open(e: TierEntry) {
    this.store.hidePreview();
    this.router.navigate(['/top'], { queryParams: { set: this.set(), size: this.size(), leader: e.row.code } });
  }

  name(code: string): string {
    return this.store.nameByCode().get(code) ?? code;
  }

  image(code: string): string {
    return this.store.imageByCode().get(code) ?? '';
  }

  title(e: TierEntry): string {
    return this.i18n.t('{players} giocatori · {cut} top cut · ×{perf}', {
      players: e.row.players,
      cut: e.row.topCut,
      perf: e.perf.toFixed(2),
    });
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
