import { Component, computed, inject, signal } from '@angular/core';
import { call, json } from '../../core/api';
import { TPipe } from '../../core/i18n/t.pipe';
import { Store } from '../../core/store';

export const PROMO_COLORS = ['Red', 'Green', 'Blue', 'Purple', 'Black', 'Yellow'] as const;
export const MAX_PROMO_PICK = 2;
/** P-999 è l'unica carta speciale con tutti i colori: per lei non c'è il limite di due */
export const maxPick = (code: string): number => (code.toUpperCase() === 'P-999' ? PROMO_COLORS.length : MAX_PROMO_PICK);

export interface PromoEntry { code: string; color: string; name: string | null }
interface PromoView { entries: PromoEntry[]; missing: PromoEntry[] }

/** aggiunge o toglie un colore dalla scelta (al massimo due, il più vecchio esce) */
export function toggleColor(picked: readonly string[], color: string, max = MAX_PROMO_PICK): string[] {
  if (picked.includes(color)) return picked.filter((c) => c !== color);
  return [...picked, color].slice(-max);
}

/** valore da inviare: "Red/Green" */
export const colorValue = (picked: readonly string[]): string => picked.join('/');

/** colori impostati a mano per i codici (soprattutto promo) che il catalogo non classifica */
@Component({
  selector: 'app-admin-promo-colors',
  imports: [TPipe],
  template: `
    <h3>{{ 'Senza colore nel catalogo' | t }} ({{ filteredMissing().length }})</h3>
    <p class="hint">{{ 'Scegli uno o due colori per ogni codice: vale per tutte le versioni che non ne hanno uno. Il catalogo resta quello delle API.' | t }}</p>
    @if (error()) {<p class="err">{{ error() }}</p>}
    <input class="find" [value]="filter()" (input)="setFilter($event)" [placeholder]="'Cerca codice o nome' | t" />
    @if (filteredMissing().length === 0) {<p class="hint">{{ 'Nessun codice senza colore.' | t }}</p>}
    @for (m of filteredMissing(); track m.code) {
      <div class="row">
        <div class="who"><b>{{ m.code }}</b><small>{{ m.name }}</small></div>
        <div class="chips">
          @for (c of colors; track c) {
            <button type="button" class="chip" [class.on]="picked(m.code).includes(c)" [attr.aria-pressed]="picked(m.code).includes(c)" (click)="toggle(m.code, c)">
              <i [class]="'dot ' + c.toLowerCase()"></i>{{ c }}
            </button>
          }
        </div>
        <button class="primary" [disabled]="picked(m.code).length === 0" (click)="save(m.code)">{{ 'Salva' | t }}</button>
      </div>
    }

    <h3>{{ 'Impostati a mano' | t }} ({{ data().entries.length }})</h3>
    @if (data().entries.length === 0) {<p class="hint">{{ 'Nessun colore impostato a mano.' | t }}</p>}
    @for (e of data().entries; track e.code) {
      <div class="row set">
        <div class="who"><b>{{ e.code }}</b><small>{{ e.name }}</small></div>
        <div class="val">{{ e.color }}</div>
        <button class="danger" (click)="remove(e.code)">{{ 'Elimina' | t }}</button>
      </div>
    }
  `,
  styles: `
    h3 { margin: 24px 0 8px; font-size: 1rem; color: #cfd4ee; }
    .hint { color: #8e96b8; font-size: .85rem; }
    .err { color: #ff8a84; }
    .find { font: inherit; color: #e8eaf6; background: #1e2340; border: 1px solid #2a3050; border-radius: 8px; padding: 7px 10px; width: 100%; max-width: 320px; margin: 4px 0 10px; box-sizing: border-box; color-scheme: dark; }
    .row { display: grid; grid-template-columns: minmax(120px, 1fr) 2fr auto; align-items: center; gap: 10px; padding: 8px 10px; border: 1px solid #2a3050; border-radius: 10px; margin-bottom: 6px; background: #171b2e; }
    .row.set { grid-template-columns: minmax(120px, 1fr) 2fr auto; }
    .who { display: grid; min-width: 0; }
    .who small { color: #8e96b8; overflow-wrap: anywhere; }
    .chips { display: flex; flex-wrap: wrap; gap: 6px; }
    button { font: inherit; color: #e8eaf6; background: #1e2340; border: 1px solid #2a3050; padding: 5px 12px; border-radius: 8px; cursor: pointer; }
    button:hover:not(:disabled) { border-color: #f5b942; }
    button:disabled { opacity: .4; cursor: default; }
    button.primary { background: #f5b942; border-color: #f5b942; color: #1a1300; font-weight: 700; }
    button.danger:hover { border-color: #ff8a84; color: #ff8a84; }
    .chip { display: inline-flex; align-items: center; gap: 6px; padding: 4px 10px; font-size: .82rem; }
    .chip.on { border-color: #f5b942; background: #2a2a1a; }
    .dot { width: 10px; height: 10px; border-radius: 50%; display: inline-block; background: #888; }
    .dot.red { background: #e5484d; } .dot.green { background: #30a46c; } .dot.blue { background: #3e63dd; }
    .dot.purple { background: #8e4ec6; } .dot.black { background: #111; border: 1px solid #8e96b8; } .dot.yellow { background: #f5d90a; }
    @media (max-width: 640px) { .row, .row.set { grid-template-columns: 1fr auto; } .chips { grid-column: 1 / 3; } }
  `,
})
export class AdminPromoColors {
  private readonly store = inject(Store);
  readonly colors = PROMO_COLORS;
  readonly data = signal<PromoView>({ entries: [], missing: [] });
  readonly error = signal('');
  readonly filter = signal('');
  private readonly choice = signal<Record<string, string[]>>({});

  readonly filteredMissing = computed(() => {
    const q = this.filter().trim().toLowerCase();
    const list = this.data().missing;
    return q ? list.filter((m) => m.code.toLowerCase().includes(q) || (m.name ?? '').toLowerCase().includes(q)) : list;
  });

  constructor() {
    void this.load();
  }

  async load() {
    try {
      this.data.set(await call<PromoView>('admin/promo-colors'));
    } catch (e) {
      this.error.set((e as Error).message);
    }
  }

  picked(code: string): string[] {
    return this.choice()[code] ?? [];
  }

  toggle(code: string, color: string) {
    this.choice.update((c) => ({ ...c, [code]: toggleColor(c[code] ?? [], color, maxPick(code)) }));
  }

  setFilter(e: Event) {
    this.filter.set((e.target as HTMLInputElement).value);
  }

  async save(code: string) {
    this.error.set('');
    try {
      await call(`admin/promo-colors/${encodeURIComponent(code)}`, json('PUT', { color: colorValue(this.picked(code)) }));
      await Promise.all([this.load(), this.store.reload()]);
    } catch (e) {
      this.error.set((e as Error).message);
    }
  }

  async remove(code: string) {
    this.error.set('');
    try {
      await call(`admin/promo-colors/${encodeURIComponent(code)}`, { method: 'DELETE' });
      await Promise.all([this.load(), this.store.reload()]);
    } catch (e) {
      this.error.set((e as Error).message);
    }
  }
}
