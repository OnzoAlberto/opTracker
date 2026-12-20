import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { call, json } from '../../core/api';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';
import { CalEvent, CalendarData, RecentTournament } from '../../core/models';
import { Store } from '../../core/store';

export const KINDS = [
  { key: 'set', label: 'Uscita di un set', icon: '📦' },
  { key: 'tournament', label: 'Torneo', icon: '🏆' },
  { key: 'other', label: 'Altro', icon: '📌' },
] as const;

/** riga della lista: evento manuale oppure torneo già giocato (dai dati dei tornei) */
export interface CalRow {
  date: string;
  title: string;
  icon: string;
  sub: string;
  url: string;
  event: CalEvent | null;
}

/** Ordina le righe: le prossime dalla più vicina, le passate dalla più recente. */
export function splitRows(rows: CalRow[], today: string): { upcoming: CalRow[]; past: CalRow[] } {
  const by = (a: CalRow, b: CalRow) => a.date.localeCompare(b.date);
  return {
    upcoming: rows.filter((r) => r.date >= today).sort(by),
    past: rows.filter((r) => r.date < today).sort((a, b) => -by(a, b)),
  };
}

interface Form {
  id: string;
  date: string;
  title: string;
  kind: CalEvent['kind'];
  url: string;
}

/** Calendario: uscite dei set e tornei grandi. L'amministratore aggiunge e modifica gli eventi a mano. */
@Component({
  selector: 'app-calendar',
  imports: [TPipe, NgTemplateOutlet],
  templateUrl: './calendar.html',
  styleUrl: './calendar.css',
})
export class Calendar {
  readonly store = inject(Store);
  private readonly i18n = inject(I18n);
  readonly kinds = KINDS;

  readonly data = signal<CalendarData>({ events: [], recent: [] });
  readonly loading = signal(true);
  readonly error = signal('');
  readonly form = signal<Form | null>(null);
  readonly formError = signal('');
  readonly confirmId = signal<string | null>(null);

  readonly admin = computed(() => this.store.me().owner && !this.store.guest());

  readonly rows = computed<CalRow[]>(() => {
    const d = this.data();
    const events = d.events.map((e) => ({
      date: e.date, title: e.title, icon: KINDS.find((k) => k.key === e.kind)?.icon ?? '📌', sub: '', url: e.url, event: e,
    }));
    const recent = d.recent.map((r: RecentTournament) => ({
      date: r.date, title: r.name, icon: '🏆',
      sub: [r.players ? `${r.players}` : '', r.winner].filter(Boolean).join(' · '), url: '', event: null,
    }));
    return [...events, ...recent];
  });

  readonly split = computed(() => splitRows(this.rows(), this.store.today()));

  constructor() {
    void this.load();
  }

  async load() {
    this.loading.set(true);
    this.error.set('');
    try {
      this.data.set(await call<CalendarData>('events'));
    } catch (e) {
      this.error.set((e as Error).message);
    } finally {
      this.loading.set(false);
    }
  }

  fmt(date: string): string {
    return new Date(date + 'T00:00:00').toLocaleDateString(undefined, { day: 'numeric', month: 'short', year: 'numeric' });
  }

  async importOfficial() {
    try {
      const r = await call<{ added: number }>('events/import', { method: 'POST' });
      this.store.notify(this.i18n.t('Eventi aggiunti: {n}', { n: r.added }));
      await this.load();
    } catch (e) {
      this.store.notify((e as Error).message, 'err');
    }
  }

  add() {
    this.formError.set('');
    this.form.set({ id: '', date: this.store.today(), title: '', kind: 'set', url: '' });
  }

  edit(e: CalEvent) {
    this.formError.set('');
    this.form.set({ id: e.id, date: e.date, title: e.title, kind: e.kind, url: e.url });
  }

  patch(p: Partial<Form>) {
    const f = this.form();
    if (f) this.form.set({ ...f, ...p });
  }

  async save() {
    const f = this.form();
    if (!f) return;
    this.formError.set('');
    try {
      const body = { date: f.date, title: f.title, kind: f.kind, url: f.url };
      await call(f.id ? `events/${f.id}` : 'events', json(f.id ? 'PUT' : 'POST', body));
      this.form.set(null);
      await this.load();
    } catch (e) {
      this.formError.set((e as Error).message);
    }
  }

  async remove(e: CalEvent) {
    if (this.confirmId() !== e.id) {
      this.confirmId.set(e.id);
      return;
    }
    this.confirmId.set(null);
    try {
      await call(`events/${e.id}`, { method: 'DELETE' });
      await this.load();
    } catch (err) {
      this.error.set((err as Error).message);
    }
  }
}
