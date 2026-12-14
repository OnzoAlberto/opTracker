import { DecimalPipe } from '@angular/common';
import { Component, computed, signal } from '@angular/core';
import { Decks } from './decks';
import { Top } from './top';
import { Wishlist } from './wishlist';
import { Value } from './value';
import { Missing } from './missing';
import { Card, Store } from './store';
import { Auth } from './auth';
import { Login } from './login';

@Component({
  selector: 'app-root',
  imports: [DecimalPipe, Decks, Top, Wishlist, Missing, Value, Login],
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  readonly menuOpen = signal(false);
  readonly missingOpen = signal(false);
  readonly view = signal<'collection' | 'decks' | 'top' | 'wishlist' | 'value'>('collection');
  readonly selectedKey = signal<string | null>(null);
  readonly search = signal('');
  readonly filter = signal<'all' | 'owned' | 'missing'>('all');
  readonly status = signal('');
  readonly busy = signal(false);

  constructor(readonly store: Store, readonly auth: Auth) {}

  readonly wishCount = computed(() => Object.values(this.store.wishlist()).reduce((a, b) => a + b, 0));

  readonly totalCopies = computed(() =>
    Object.values(this.store.collection()).reduce((a, b) => a + b, 0),
  );

  readonly selectedSet = computed(() => {
    const sets = this.store.sets();
    return sets.find((s) => s.key === this.selectedKey()) ?? sets[0] ?? null;
  });

  readonly fType = signal('');
  readonly fColor = signal('');
  readonly fCost = signal('');
  readonly fAttr = signal('');
  readonly fCounter = signal('');
  readonly fRarity = signal('');
  readonly fArch = signal('');

  private uniq(values: string[], numeric = false): string[] {
    const u = [...new Set(values.map((v) => v.trim()).filter((v) => v && v !== '-'))];
    return u.sort((a, b) => (numeric ? Number(a) - Number(b) : a.localeCompare(b)));
  }

  readonly options = computed(() => {
    const cs = this.selectedSet()?.cards ?? [];
    return {
      types: this.uniq(cs.map((c) => c.type)),
      colors: this.uniq(cs.flatMap((c) => this.colors(c.color))).map((c) => c.charAt(0).toUpperCase() + c.slice(1)),
      costs: this.uniq(cs.map((c) => c.cost), true),
      attrs: this.uniq(cs.flatMap((c) => c.attribute.split('/'))),
      counters: this.uniq(cs.map((c) => c.counter), true),
      rarities: this.uniq(cs.flatMap((c) => c.versions.map((v) => v.rarity))),
      archs: this.uniq(cs.flatMap((c) => c.subTypes.split(/[\/,]/))),
    };
  });

  readonly filtersActive = computed(
    () =>
      !!(this.fType() || this.fColor() || this.fCost() || this.fAttr() || this.fCounter() || this.fRarity() || this.fArch()),
  );

  resetFilters() {
    [this.fType, this.fColor, this.fCost, this.fAttr, this.fCounter, this.fRarity, this.fArch].forEach((f) => f.set(''));
  }

  readonly cards = computed<Card[]>(() => {
    const set = this.selectedSet();
    if (!set) return [];
    const q = this.search().trim().toLowerCase();
    const f = this.filter();
    const col = this.store.collection();
    const type = this.fType();
    const color = this.fColor().toLowerCase();
    const cost = this.fCost();
    const attr = this.fAttr();
    const counter = this.fCounter();
    const rarity = this.fRarity();
    const arch = this.fArch().trim().toLowerCase();
    return set.cards
      .filter(
        (c) =>
          (!type || c.type === type) &&
          (!color || this.colors(c.color).includes(color)) &&
          (!cost || c.cost === cost) &&
          (!attr || c.attribute.split('/').map((a) => a.trim()).includes(attr)) &&
          (!counter || c.counter === counter) &&
          (!arch || c.subTypes.toLowerCase().includes(arch)),
      )
      .map((c) => ({
        ...c,
        versions: c.versions.filter((v) => {
          const n = col[v.imageId] ?? 0;
          return (
            (f === 'all' || (f === 'owned' ? n > 0 : n === 0)) && (!rarity || v.rarity === rarity)
          );
        }),
      }))
      .filter(
        (c) =>
          c.versions.length > 0 &&
          (!q || c.name.toLowerCase().includes(q) || c.code.toLowerCase().includes(q)),
      );
  });

  readonly value = computed(() => {
    const set = this.selectedSet();
    this.store.collection();
    return set ? this.store.setValue(set) : { owned: 0, total: 0 };
  });

  readonly progress = computed(() => {
    const set = this.selectedSet();
    this.store.collection();
    return set ? this.store.setProgress(set) : { owned: 0, total: 0 };
  });

  go(v: 'collection' | 'decks' | 'top' | 'wishlist' | 'value') {
    this.store.hidePreview();
    this.view.set(v);
  }

  updated(): string {
    const u = this.store.meta().updatedAt;
    return u ? new Date(u).toLocaleDateString('it-IT') : '';
  }

  async importApi() {
    this.busy.set(true);
    this.store.notify('Aggiorno il catalogo…', 'info', 'work');
    try {
      const r = await this.store.importFromApi();
      const det = Object.entries(r.counts ?? {}).map(([k, v]) => `${k.replace('all', '').replace('Cards', '')} ${v}`).join(', ');
      this.store.notify(`Catalogo aggiornato: ${r.count} versioni (${det}).` + (r.errors?.length ? ` Errori: ${r.errors.join(' | ')}` : ''), 'ok', 'work');
    } catch (e) {
      this.store.notify(`Import automatico non riuscito (${(e as Error).message}). Scarica i JSON da optcgapi.com e caricali con "Carica JSON".`, 'err', 'work');
    } finally {
      this.busy.set(false);
    }
  }

  async syncPrices() {
    this.busy.set(true);
    this.store.notify('Aggiorno i prezzi da CardTrader…', 'info', 'work');
    try {
      const r = await this.store.syncCardTrader();
      this.store.notify(r.matched > 0
          ? `Prezzi CardTrader aggiornati: ${r.matched} versioni con prezzo (${r.blueprints} carte lette${r.noCode ? `, ${r.noCode} senza codice riconosciuto` : ''}).`
          : `Nessun prezzo abbinato (${r.blueprints} carte lette, ${r.noCode} senza codice riconosciuto).`, 'ok', 'work');
    } catch (e) {
      this.store.notify(`Prezzi CardTrader non aggiornati: ${(e as Error).message}`, 'err', 'work');
    } finally {
      this.busy.set(false);
    }
  }

  async importFiles(ev: Event) {
    const input = ev.target as HTMLInputElement;
    if (!input.files?.length) return;
    try {
      const n = await this.store.importFromFiles(input.files);
      this.store.notify(`Catalogo aggiornato: ${n} versioni di carte.`);
    } catch (e) {
      this.store.notify(`File non valido: ${(e as Error).message}`, 'err');
    }
    input.value = '';
  }

  exportCollection() {
    const blob = new Blob([this.store.exportCollection()], { type: 'application/json' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = 'collezione-optcg.json';
    a.click();
    URL.revokeObjectURL(a.href);
  }

  colors(c: string): string[] {
    return (c || '').split('/').map((x) => x.trim().toLowerCase()).filter(Boolean);
  }

  onSearch(ev: Event) {
    this.search.set((ev.target as HTMLInputElement).value);
  }

  val(ev: Event): string {
    return (ev.target as HTMLInputElement | HTMLSelectElement).value;
  }

  onFilter(ev: Event) {
    this.filter.set((ev.target as HTMLSelectElement).value as 'all' | 'owned' | 'missing');
  }
}
