import { Component, signal } from '@angular/core';
import { call } from '../../core/api';
import { TPipe } from '../../core/i18n/t.pipe';

export interface Report { id: string; at: string; kind: string; message: string; contact: string; page: string; lang: string; browser: string }

/** elenco delle segnalazioni ricevute (solo amministratore) */
@Component({
  selector: 'app-admin-reports',
  imports: [TPipe],
  template: `
    <h3>{{ 'Segnalazioni' | t }} ({{ reports().length }})</h3>
    @if (error()) {<p class="err">{{ error() }}</p>}
    @if (!error() && reports().length === 0) {<p class="hint">{{ 'Nessuna segnalazione.' | t }}</p>}
    @for (r of reports(); track r.id) {
      <article class="rep">
        <div class="head">
          <span>{{ r.kind === 'idea' ? '💡' : '🐞' }} {{ r.at.slice(0, 16).replace('T', ' ') }} UTC</span>
          <button class="danger" (click)="remove(r.id)">{{ confirm() === r.id ? ('Conferma' | t) : ('Elimina' | t) }}</button>
        </div>
        <p class="msg">{{ r.message }}</p>
        <small>{{ r.page }} · {{ r.lang }}@if (r.contact) { · {{ r.contact }}}<br />{{ r.browser }}</small>
      </article>
    }
  `,
  styles: `
    h3 { margin: 28px 0 8px; font-size: 1rem; color: #cfd4ee; }
    .hint { color: #8e96b8; font-size: .85rem; }
    .err { color: #ff8a84; }
    .rep { border: 1px solid #2a3050; border-radius: 10px; padding: 10px 12px; margin-bottom: 8px; background: #171b2e; }
    .head { display: flex; justify-content: space-between; align-items: center; gap: 8px; color: #8e96b8; font-size: .85rem; }
    .msg { margin: 6px 0; white-space: pre-wrap; overflow-wrap: anywhere; }
    small { color: #8e96b8; overflow-wrap: anywhere; }
    button { font: inherit; color: #e8eaf6; background: #1e2340; border: 1px solid #2a3050; padding: 4px 10px; border-radius: 8px; cursor: pointer; }
    button.danger:hover { border-color: #ff8a84; color: #ff8a84; }
  `,
})
export class AdminReports {
  readonly reports = signal<Report[]>([]);
  readonly error = signal('');
  readonly confirm = signal<string | null>(null);

  constructor() {
    void this.load();
  }

  async load() {
    try {
      this.reports.set(await call<Report[]>('reports'));
    } catch (e) {
      this.error.set((e as Error).message);
    }
  }

  async remove(id: string) {
    if (this.confirm() !== id) {
      this.confirm.set(id);
      return;
    }
    this.confirm.set(null);
    try {
      await call(`reports/${id}`, { method: 'DELETE' });
      await this.load();
    } catch (e) {
      this.error.set((e as Error).message);
    }
  }
}
