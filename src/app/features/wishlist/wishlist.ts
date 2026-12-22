import { Component, computed, inject, signal } from '@angular/core';
import { VersionRef } from '../../core/models';
import { rarityRank } from '../../core/catalog.utils';
import { Store } from '../../core/store';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';

interface Line extends VersionRef {
  qty: number;
  owned: number;
}

@Component({
  selector: 'app-wishlist',
  imports: [TPipe],
  templateUrl: './wishlist.html',
  styleUrl: './wishlist.css',
})
export class Wishlist {
  private readonly i18n = inject(I18n);
  readonly tab = signal<'wish' | 'trade'>('wish');

  constructor(readonly store: Store) {}

  private sort(a: Line, b: Line) {
    return a.setKey.localeCompare(b.setKey) || a.code.localeCompare(b.code, undefined, { numeric: true }) || rarityRank(a.rarity) - rarityRank(b.rarity);
  }

  readonly wish = computed<Line[]>(() => {
    const idx = this.store.versionIndex();
    return Object.entries(this.store.wishlist())
      .map(([id, qty]) => ({ v: idx.get(id), qty }))
      .filter((x): x is { v: VersionRef; qty: number } => !!x.v)
      .map(({ v, qty }) => ({ ...v, qty, owned: this.store.qty(v.imageId) }))
      .sort((a, b) => this.sort(a, b));
  });

  /** true se il prezzo della riga è alla soglia o sotto */
  hit(l: Line): boolean {
    const limit = this.store.alertOf(l.imageId);
    return limit > 0 && l.price > 0 && l.price <= limit;
  }

  setAlert(l: Line, e: Event) {
    this.store.setAlert(l.imageId, parseFloat((e.target as HTMLInputElement).value.replace(',', '.')));
  }

  readonly wishCost = computed(() => this.wish().reduce((a, l) => a + l.qty * l.price, 0));
  readonly wishCount = computed(() => this.wish().reduce((a, l) => a + l.qty, 0));

  readonly trade = computed<Line[]>(() => {
    const idx = this.store.versionIndex();
    const keep = this.store.keep();
    return Object.entries(this.store.collection())
      .map(([id, owned]) => ({ v: idx.get(id), owned }))
      .filter((x): x is { v: VersionRef; owned: number } => !!x.v && x.owned > keep)
      .map(({ v, owned }) => ({ ...v, owned, qty: owned - keep }))
      .sort((a, b) => this.sort(a, b));
  });

  readonly tradeValue = computed(() => this.trade().reduce((a, l) => a + l.qty * l.price, 0));
  readonly tradeCount = computed(() => this.trade().reduce((a, l) => a + l.qty, 0));

  private text(title: string, lines: Line[]): string {
    return `${title}\n` + lines.map((l) => `${l.qty}x ${l.code}${l.label !== 'Base' ? ` (${l.label})` : ''} ${l.name} [${l.rarity}]`).join('\n');
  }

  async copy() {
    const t = this.tab() === 'wish' ? this.text(this.i18n.t('Cerco:'), this.wish()) : this.text(this.i18n.t('Scambio:'), this.trade());
    try {
      await this.store.copyText(t);
      this.store.notify(this.i18n.t('Copiato negli appunti.'));
    } catch {
      this.store.notify(this.i18n.t('Copia non riuscita: il browser non lo permette qui.'), 'err');
    }
  }

  keepChange(ev: Event) {
    this.store.setKeep(Number((ev.target as HTMLInputElement).value));
  }
}
