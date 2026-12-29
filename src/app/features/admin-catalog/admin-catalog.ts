import { Component, HostListener, computed, inject, signal } from '@angular/core';
import { call, json } from '../../core/api';
import { AdminCard, AdminField } from '../../core/models';
import { AdminPriceAudit } from './admin-price-audit';
import { AdminPromoColors } from './admin-promo-colors';
import { AdminReports } from './admin-reports';
import { Store } from '../../core/store';
import { TPipe } from '../../core/i18n/t.pipe';

/** campi del catalogo modificabili a mano (chiave del JSON ed etichetta, chiave di traduzione) */
export const CARD_FIELDS = [
  { key: 'card_name', label: 'Nome' },
  { key: 'set_name', label: 'Set' },
  { key: 'rarity', label: 'Rarità' },
  { key: 'card_color', label: 'Colore' },
  { key: 'card_type', label: 'Tipo' },
  { key: 'card_image', label: 'Immagine (URL https)' },
  { key: 'card_cost', label: 'Costo' },
  { key: 'card_power', label: 'Potere' },
  { key: 'counter_amount', label: 'Counter' },
  { key: 'attribute', label: 'Attributo' },
  { key: 'sub_types', label: 'Sottotipi' },
] as const;

interface Conflict {
  card: AdminCard;
  field: AdminField;
}

interface Resolving extends Conflict {
  value: string;
}

interface Form {
  mode: 'new' | 'edit';
  setId: string;
  imageId: string;
  values: Record<string, string>;
}

/** sezione riservata all'amministratore: carte aggiunte o corrette a mano e conflitti con i dati delle API */
@Component({
  selector: 'app-admin-catalog',
  imports: [TPipe, AdminReports, AdminPromoColors, AdminPriceAudit],
  templateUrl: './admin-catalog.html',
  styleUrl: './admin-catalog.css',
})
export class AdminCatalog {
  readonly store = inject(Store);
  readonly fields = CARD_FIELDS;
  readonly tab = signal<'catalog' | 'promo' | 'prices' | 'reports'>('catalog');

  readonly cards = signal<AdminCard[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly form = signal<Form | null>(null);
  readonly formError = signal('');
  readonly resolving = signal<Resolving | null>(null);

  /** un campo per riga: tutti quelli in conflitto, le carte con conflitti per prime */
  readonly conflicts = computed<Conflict[]>(() =>
    this.cards().flatMap((card) => card.fields.filter((f) => f.conflict).map((field) => ({ card, field }))),
  );

  constructor() {
    void this.load();
  }

  async load() {
    this.loading.set(true);
    this.error.set('');
    try {
      this.cards.set(await call<AdminCard[]>('admin/catalog/cards'));
    } catch (e) {
      this.error.set((e as Error).message);
    } finally {
      this.loading.set(false);
    }
  }

  label(field: string): string {
    return CARD_FIELDS.find((f) => f.key === field)?.label ?? field;
  }

  /** testo di un valore: i campi vuoti si mostrano come trattino */
  show(v: string | null): string {
    return v == null || v === '' ? '—' : v;
  }

  // ---- aggiunta e modifica
  openNew() {
    this.formError.set('');
    this.form.set({ mode: 'new', setId: '', imageId: '', values: {} });
  }

  openEdit(card: AdminCard) {
    const raw = this.store.catalog().find((c) => c.card_image_id === card.imageId) as unknown as Record<string, string | null> | undefined;
    const values: Record<string, string> = {};
    for (const f of CARD_FIELDS) values[f.key] = raw?.[f.key] ?? '';
    this.formError.set('');
    this.form.set({ mode: 'edit', setId: card.setId ?? '', imageId: card.imageId, values });
  }

  setValue(key: string, e: Event) {
    const f = this.form();
    if (f) this.form.set({ ...f, values: { ...f.values, [key]: (e.target as HTMLInputElement).value } });
  }

  setCode(key: 'setId' | 'imageId', e: Event) {
    const f = this.form();
    if (f) this.form.set({ ...f, [key]: (e.target as HTMLInputElement).value });
  }

  async saveForm() {
    const f = this.form();
    if (!f) return;
    this.formError.set('');
    try {
      if (f.mode === 'new') {
        await call('admin/catalog/cards', json('POST', { ...f.values, card_set_id: f.setId, card_image_id: f.imageId }));
      } else {
        await call(`admin/catalog/cards/${encodeURIComponent(f.imageId)}`, json('PUT', f.values));
      }
      this.form.set(null);
      await this.refresh();
    } catch (e) {
      this.formError.set((e as Error).message);
    }
  }

  async remove(card: AdminCard) {
    if (!confirm(`${card.imageId} — ${card.name ?? ''}`)) return;
    try {
      await call(`admin/catalog/cards/${encodeURIComponent(card.imageId)}`, { method: 'DELETE' });
      await this.refresh();
    } catch (e) {
      this.error.set((e as Error).message);
    }
  }

  // ---- conflitti
  openResolve(c: Conflict) {
    this.resolving.set({ ...c, value: c.field.mine ?? '' });
  }

  setResolveValue(e: Event) {
    const r = this.resolving();
    if (r) this.resolving.set({ ...r, value: (e.target as HTMLInputElement).value });
  }

  async resolve(action: 'api' | 'mine') {
    const r = this.resolving();
    if (!r) return;
    try {
      await call(
        `admin/catalog/cards/${encodeURIComponent(r.card.imageId)}/resolve`,
        json('POST', { field: r.field.field, action, value: action === 'mine' ? r.value : null }),
      );
      this.resolving.set(null);
      await this.refresh();
    } catch (e) {
      this.error.set((e as Error).message);
      this.resolving.set(null);
    }
  }

  /** ricarica elenco admin e catalogo mostrato nel resto dell'app */
  private async refresh() {
    await Promise.all([this.load(), this.store.reload()]);
  }

  @HostListener('document:keydown.escape')
  close() {
    this.form.set(null);
    this.resolving.set(null);
  }
}
