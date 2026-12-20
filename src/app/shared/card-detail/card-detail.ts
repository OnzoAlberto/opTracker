import { Component, HostListener, computed, effect, signal } from '@angular/core';
import { CardView } from '../../core/card-view';
import { TPipe } from '../../core/i18n/t.pipe';
import { CardUsage, Card, PriceHistory, Version } from '../../core/models';
import { Store } from '../../core/store';

/** Modale di dettaglio carta: versioni, dati e uso nelle liste dei tornei. */
@Component({
  selector: 'app-card-detail',
  imports: [TPipe],
  templateUrl: './card-detail.html',
  styleUrl: './card-detail.css',
})
export class CardDetail {
  readonly picked = signal<string | null>(null);
  readonly usage = signal<CardUsage | null>(null);
  readonly usageFailed = signal(false);
  readonly history = signal<PriceHistory | null>(null);

  /** serie del prezzo della versione scelta */
  readonly points = computed(() => this.history()?.versions.find((v) => v.imageId === this.version()?.imageId)?.points ?? []);

  /** grafico a scalini: percorso SVG (viewBox 300x90) e estremi */
  readonly chart = computed(() => {
    const pts = this.points();
    if (pts.length < 2) return null;
    const t = (d: string) => new Date(d).getTime();
    const t0 = t(pts[0].d);
    const t1 = Math.max(t(pts[pts.length - 1].d), t0 + 86400000);
    const lo = Math.min(...pts.map((x) => x.p));
    const hi = Math.max(...pts.map((x) => x.p));
    const span = hi - lo || 1;
    const X = (d: string) => 6 + (294 * (t(d) - t0)) / (t1 - t0);
    const Y = (p: number) => 84 - (78 * (p - lo)) / span;
    let path = `M${X(pts[0].d).toFixed(1)},${Y(pts[0].p).toFixed(1)}`;
    for (let i = 1; i < pts.length; i++) path += ` H${X(pts[i].d).toFixed(1)} V${Y(pts[i].p).toFixed(1)}`;
    path += ` H294`;
    return { path, lo, hi, from: pts[0].d, to: pts[pts.length - 1].d };
  });

  readonly card = computed<Card | null>(() => {
    const code = this.view.code();
    if (!code) return null;
    for (const s of this.store.sets()) {
      const c = s.cards.find((x) => x.code.toUpperCase() === code);
      if (c) return c;
    }
    return null;
  });

  readonly version = computed<Version | null>(() => {
    const c = this.card();
    return c ? (c.versions.find((v) => v.imageId === this.picked()) ?? c.versions[0] ?? null) : null;
  });

  constructor(readonly view: CardView, readonly store: Store) {
    effect(() => {
      const code = this.view.code();
      this.picked.set(null);
      this.usage.set(null);
      this.usageFailed.set(false);
      this.history.set(null);
      if (!code) return;
      if (!this.store.guest()) {
        this.store.priceHistory(code).then(
          (h) => this.history.update((cur) => (this.view.code() === code ? h : cur)),
          () => undefined,
        );
      }
      this.store.cardUsage(code).then(
        (u) => this.usage.update((cur) => (this.view.code() === code ? u : cur)),
        () => this.usageFailed.set(true),
      );
    });
  }

  @HostListener('document:keydown.escape')
  close() {
    if (this.view.code()) this.view.close();
  }

  image(code: string): string {
    return this.store.imageByCode().get(code) ?? '';
  }

  openLeader(code: string) {
    this.view.open(code);
  }
}
