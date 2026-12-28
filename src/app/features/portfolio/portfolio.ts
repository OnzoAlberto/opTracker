import { Component, computed, inject, signal } from '@angular/core';
import { PortfolioRow, Snapshot } from '../../core/models';
import { Store } from '../../core/store';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';
import { GROWTH_PERIODS, GrowthUnit, growthEur, growthPct } from './growth';

type Sort = 'gain' | 'loss' | 'value' | 'name' | 'trend';

@Component({
  selector: 'app-portfolio',
  imports: [TPipe],
  templateUrl: './portfolio.html',
  styleUrl: './portfolio.css',
})
export class Portfolio {
  private readonly i18n = inject(I18n);
  readonly sort = signal<Sort>('value');
  readonly search = signal('');
  readonly editing = signal<PortfolioRow | null>(null);
  readonly buyInput = signal('');
  readonly periods = GROWTH_PERIODS;
  readonly days = signal<number>(7);
  readonly unit = signal<GrowthUnit>('pct');
  /** prezzo di N giorni fa delle versioni cambiate da allora */
  private readonly since = signal<Record<string, number>>({});

  constructor(readonly store: Store) {}

  readonly p = computed(() => this.store.portfolio());
  readonly gain = computed(() => this.p().value - this.p().cost);
  readonly gainPct = computed(() => (this.p().cost > 0 ? (this.gain() / this.p().cost) * 100 : 0));

  readonly rows = computed(() => {
    const q = this.search().trim().toLowerCase();
    const list = this.p().rows.filter((r) => !q || r.code.toLowerCase().includes(q) || r.name.toLowerCase().includes(q));
    const by: Record<Sort, (a: PortfolioRow, b: PortfolioRow) => number> = {
      gain: (a, b) => b.gain - a.gain,
      loss: (a, b) => a.gain - b.gain,
      value: (a, b) => b.now * b.qty - a.now * a.qty,
      name: (a, b) => a.code.localeCompare(b.code, undefined, { numeric: true }),
      trend: (a, b) => this.trend(b) - this.trend(a) || b.now * b.qty - a.now * a.qty,
    };
    return [...list].sort(by[this.sort()]);
  });

  /** crescita % del prezzo nel periodo scelto */
  growth(r: PortfolioRow): number {
    return growthPct(r.now, this.since()[r.imageId], r.est);
  }

  /** crescita in euro per copia nel periodo scelto */
  growthMoney(r: PortfolioRow): number {
    return growthEur(r.now, this.since()[r.imageId], r.est);
  }

  /** valore con cui si ordina e si mostra, nell'unità scelta */
  trend(r: PortfolioRow): number {
    return this.unit() === 'pct' ? this.growth(r) : this.growthMoney(r);
  }

  trendText(r: PortfolioRow): string {
    return this.unit() === 'pct' ? this.pctText(this.growth(r)) : this.signed(this.growthMoney(r));
  }

  setUnit(u: string) {
    this.unit.set(u === 'eur' ? 'eur' : 'pct');
  }

  setSort(v: Sort) {
    this.sort.set(v);
    if (v === 'trend') void this.loadTrend();
  }

  setDays(n: number) {
    this.days.set(n);
    void this.loadTrend();
  }

  private async loadTrend() {
    try {
      this.since.set((await this.store.priceChanges(this.days())).since);
    } catch {
      this.since.set({});
    }
  }

  // --- grafico ---
  readonly W = 760;
  readonly H = 240;
  private readonly pad = { l: 84, r: 16, t: 14, b: 28 };

  readonly chart = computed(() => {
    const s: Snapshot[] = this.store.snapshots();
    if (s.length === 0) return null;
    const { l, r, t, b } = this.pad;
    const times = s.map((x) => new Date(x.date).getTime());
    const t0 = times[0];
    const t1 = times[times.length - 1];
    const vals = s.flatMap((x) => [x.value, x.cost]);
    let lo = Math.min(...vals);
    let hi = Math.max(...vals);
    if (hi === lo) {
      hi += 1;
      lo = Math.max(0, lo - 1);
    }
    const m = (hi - lo) * 0.1;
    lo = Math.max(0, lo - m);
    hi += m;
    const x = (i: number) => (t1 === t0 ? (l + (this.W - r)) / 2 : l + ((times[i] - t0) / (t1 - t0)) * (this.W - l - r));
    const y = (v: number) => t + (1 - (v - lo) / (hi - lo)) * (this.H - t - b);
    const path = (k: 'value' | 'cost') => s.map((p, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)},${y(p[k]).toFixed(1)}`).join(' ');
    const ticks = [0, 0.5, 1].map((f) => ({ y: y(lo + (hi - lo) * f), label: lo + (hi - lo) * f }));
    return {
      value: path('value'),
      cost: path('cost'),
      ticks,
      points: s.map((p, i) => ({ x: x(i), y: y(p.value), date: p.date, v: p.value, c: p.cost })),
      first: s[0].date,
      last: s[s.length - 1].date,
      left: l,
      right: this.W - r,
      base: this.H - b,
    };
  });

  open(r: PortfolioRow) {
    this.editing.set(r);
    this.buyInput.set(String(r.buy));
  }

  close() {
    this.editing.set(null);
  }

  save() {
    const r = this.editing();
    if (!r) return;
    const n = parseFloat(this.buyInput().replace(',', '.'));
    if (!isFinite(n) || n < 0) return;
    this.store.setHolding(r.imageId, { buy: n, since: r.since || this.store.today() });
    this.close();
  }

  onBuy(ev: Event) {
    this.buyInput.set((ev.target as HTMLInputElement).value);
  }

  readonly noPrice = computed(() => this.p().rows.filter((r) => r.buy <= 0).length);

  pct(r: PortfolioRow): number {
    return r.buy > 0 ? ((r.now - r.buy) / r.buy) * 100 : 0;
  }

  /** percentuale con segno, arrotondata: 1 decimale sotto il 100%, intera fino al 1000%, poi abbreviata (es. +1,7M%) */
  pctText(n: number): string {
    const a = Math.abs(n);
    const opts: Intl.NumberFormatOptions = a >= 1000 ? { notation: 'compact', maximumFractionDigits: 1 } : { maximumFractionDigits: a >= 100 ? 0 : 1 };
    return (n > 0 ? '+' : n < 0 ? '−' : '') + new Intl.NumberFormat(this.i18n.locale(), opts).format(a) + '%';
  }

  signed(n: number): string {
    return (n > 0 ? '+' : n < 0 ? '−' : '') + this.store.money(Math.abs(n));
  }

  /** indice del punto più vicino al puntatore (null se il mouse è fuori) */
  readonly hover = signal<number | null>(null);

  readonly tip = computed(() => {
    const i = this.hover();
    const c = this.chart();
    const s = this.store.snapshots();
    if (i === null || !c || !s[i]) return null;
    const pt = c.points[i];
    return { left: (pt.x / this.W) * 100, top: (pt.y / this.H) * 100, date: s[i].date, v: s[i].value, c: s[i].cost, x: pt.x, y: pt.y };
  });

  onMove(ev: PointerEvent) {
    const c = this.chart();
    if (!c) return;
    const r = (ev.currentTarget as Element).getBoundingClientRect();
    const vx = ((ev.clientX - r.left) / r.width) * this.W;
    let best = 0;
    c.points.forEach((pt, i) => {
      if (Math.abs(pt.x - vx) < Math.abs(c.points[best].x - vx)) best = i;
    });
    this.hover.set(best);
  }

  d(date: string): string {
    return date ? new Date(date).toLocaleDateString(this.i18n.locale()) : '–';
  }
}
