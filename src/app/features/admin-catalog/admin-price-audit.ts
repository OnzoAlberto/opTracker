import { Component, computed, inject, signal } from '@angular/core';
import { TPipe } from '../../core/i18n/t.pipe';
import { PriceAudit, Store } from '../../core/store';

/** righe che contengono il testo cercato (senza maiuscole), tutte se il testo è vuoto */
export function matching(lines: readonly string[] | undefined, q: string): string[] {
  const t = q.trim().toLowerCase();
  return (lines ?? []).filter((l) => !t || l.toLowerCase().includes(t));
}

/** rapporto dell'ultima sincronizzazione con CardTrader: anomalie di abbinamento, blueprint senza codice, codici fuori catalogo */
@Component({
  selector: 'app-admin-price-audit',
  imports: [TPipe],
  template: `
    <div class="bar">
      <h3>{{ 'Prezzi CardTrader' | t }}</h3>
      <button (click)="load()">{{ 'Ricarica' | t }}</button>
      <button (click)="store.downloadPriceAudit()">{{ 'Scarica file' | t }}</button>
    </div>
    @if (error()) {<p class="err">{{ error() }}</p>}
    @if (audit(); as a) {
      @if (!a.at) {
        <p class="hint">{{ 'Nessun rapporto: aggiorna prima i prezzi dal menu.' | t }}</p>
      } @else {
        <p class="hint">{{ 'Ultima sincronizzazione' | t }}: {{ a.at.slice(0, 16).replace('T', ' ') }} UTC</p>
        <input class="find" [value]="filter()" (input)="filter.set($any($event.target).value)" [placeholder]="'Cerca codice o testo' | t" />
        @for (s of sections(); track s.key) {
          <h4>{{ s.title | t }} ({{ s.all }}@if (s.lines.length !== s.all) { · {{ s.lines.length }} }) </h4>
          @if (s.all === 0) {<p class="hint">{{ 'Nessuna voce.' | t }}</p>}
          <ul>@for (l of s.lines; track $index) {<li>{{ l }}</li>}</ul>
        }
      }
    }
  `,
  styles: `
    h3 { margin: 24px 0 8px; font-size: 1rem; color: #cfd4ee; }
    h4 { margin: 18px 0 6px; font-size: .92rem; color: #cfd4ee; }
    .bar { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
    .hint { color: #8e96b8; font-size: .85rem; }
    .err { color: #ff8a84; }
    .find { font: inherit; color: #e8eaf6; background: #1e2340; border: 1px solid #2a3050; border-radius: 8px; padding: 7px 10px; width: 100%; max-width: 320px; margin: 4px 0 6px; box-sizing: border-box; color-scheme: dark; }
    ul { list-style: none; margin: 0; padding: 0; max-height: 360px; overflow: auto; border: 1px solid #2a3050; border-radius: 10px; background: #171b2e; }
    li { padding: 5px 10px; border-bottom: 1px solid #20253f; font-size: .82rem; overflow-wrap: anywhere; }
    button { font: inherit; color: #e8eaf6; background: #1e2340; border: 1px solid #2a3050; padding: 4px 12px; border-radius: 8px; cursor: pointer; }
    button:hover { border-color: #f5b942; }
  `,
})
export class AdminPriceAudit {
  readonly store = inject(Store);
  readonly audit = signal<PriceAudit | null>(null);
  readonly error = signal('');
  readonly filter = signal('');

  readonly sections = computed(() => {
    const a = this.audit();
    if (!a) return [];
    const q = this.filter();
    return [
      { key: 'issues', title: 'Anomalie di abbinamento', all: a.issues?.length ?? 0, lines: matching(a.issues, q) },
      { key: 'noCode', title: 'Blueprint senza codice', all: a.noCode?.length ?? 0, lines: matching(a.noCode, q) },
      { key: 'missing', title: 'Codici non nel catalogo', all: a.notInCatalog?.length ?? 0, lines: matching(a.notInCatalog, q) },
    ];
  });

  constructor() {
    void this.load();
  }

  async load() {
    this.error.set('');
    try {
      this.audit.set(await this.store.priceAudit());
    } catch (e) {
      this.error.set((e as Error).message);
    }
  }
}
