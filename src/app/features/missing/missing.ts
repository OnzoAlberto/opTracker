import { Component, computed, inject, input, output, signal } from '@angular/core';
import { VersionRef } from '../../core/models';
import { rarityRank } from '../../core/catalog.utils';
import { Store } from '../../core/store';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';

@Component({
  selector: 'app-missing',
  imports: [TPipe],
  templateUrl: './missing.html',
  styleUrl: './missing.css',
})
export class Missing {
  private readonly i18n = inject(I18n);
  readonly setKey = input.required<string>();
  readonly closed = output<void>();
  readonly baseOnly = signal(false);

  constructor(readonly store: Store) {}

  readonly set = computed(() => {
    return this.store.sets().find((s) => s.key === this.setKey()) ?? null;
  });

  readonly groups = computed(() => {
    const s = this.set();
    if (!s) return [];
    const base = this.baseOnly();
    const by = new Map<string, { rarity: string; total: number; missing: VersionRef[] }>();
    for (const c of s.cards)
      for (const v of c.versions) {
        if (base && v.label !== 'Base') continue;
        const g = by.get(v.rarity) ?? by.set(v.rarity, { rarity: v.rarity, total: 0, missing: [] }).get(v.rarity)!;
        g.total++;
        if (this.store.qty(v.imageId) === 0)
          g.missing.push({ imageId: v.imageId, code: c.code, name: c.name, label: v.label, rarity: v.rarity, image: v.image, price: v.price, est: !!v.est, setKey: s.key });
      }
    return [...by.values()]
      .sort((a, b) => rarityRank(a.rarity) - rarityRank(b.rarity) || a.rarity.localeCompare(b.rarity))
      .map((g) => ({ ...g, cost: g.missing.reduce((a, v) => a + v.price, 0), open: false }));
  });

  readonly open = signal<string | null>(null);

  readonly totals = computed(() => {
    const g = this.groups();
    const missing = g.reduce((a, x) => a + x.missing.length, 0);
    const total = g.reduce((a, x) => a + x.total, 0);
    return { missing, total, cost: g.reduce((a, x) => a + x.cost, 0), unpriced: g.reduce((a, x) => a + x.missing.filter((v) => v.price <= 0).length, 0) };
  });

  toggle(r: string) {
    this.open.set(this.open() === r ? null : r);
  }

  addAll(list: VersionRef[]) {
    for (const v of list) if (this.store.wanted(v.imageId) === 0) this.store.setWanted(v.imageId, 1);
  }

  wish(v: VersionRef) {
    this.store.setWanted(v.imageId, this.store.wanted(v.imageId) ? 0 : 1);
  }

  async copy() {
    const s = this.set();
    const lines = this.groups().flatMap((g) => g.missing.map((v) => `1x ${v.code}${v.label !== 'Base' ? ` (${v.label})` : ''} ${v.name} [${v.rarity}]`));
    try {
      await this.store.copyText(this.i18n.t('Mi mancano ({set}):', { set: s?.label }) + '\n' + lines.join('\n'));
      this.store.notify(this.i18n.t('Copiato negli appunti.'));
    } catch {
      this.store.notify(this.i18n.t('Copia non riuscita: il browser non lo permette qui.'), 'err');
    }
  }
}
