import { DecimalPipe } from '@angular/common';
import { Component, inject, computed, signal } from '@angular/core';
import { COLORS, parseColors } from '../../core/catalog.utils';
import { Card } from '../../core/models';
import { TPipe } from '../../core/i18n/t.pipe';
import { CardView } from '../../core/card-view';
import { Store } from '../../core/store';
import { MultiSelect } from '../../shared/multi-select/multi-select';
import { Missing } from '../missing/missing';

/** Vista "Collezione": set, filtri e griglia delle carte con le quantità possedute. */
@Component({
  selector: 'app-collection',
  imports: [DecimalPipe, Missing, MultiSelect, TPipe],
  styleUrl: './collection.css',
  templateUrl: './collection.html',
})
export class Collection {
  readonly missingOpen = signal(false);
  readonly selectedKey = signal<string | null>(null);
  readonly search = signal('');
  readonly filter = signal<'all' | 'owned' | 'missing'>('all');

  readonly view = inject(CardView);

  constructor(readonly store: Store) {
    // link dalle pagine pubbliche dei set: /collection?set=OP01
    const set = new URLSearchParams(location.search).get('set');
    if (set) this.selectedKey.set(set.toUpperCase());
  }

  readonly selectedSet = computed(() => {
    const sets = this.store.sets();
    return sets.find((s) => s.key === this.selectedKey()) ?? sets[0] ?? null;
  });

  readonly fType = signal<string[]>([]);
  readonly fColor = signal<string[]>([]);
  readonly fCost = signal<string[]>([]);
  readonly fAttr = signal<string[]>([]);
  readonly fCounter = signal<string[]>([]);
  readonly fRarity = signal<string[]>([]);
  readonly fArch = signal('');

  private uniq(values: string[], numeric = false): string[] {
    const u = [...new Set(values.map((v) => v.trim()).filter((v) => v && v !== '-'))];
    return u.sort((a, b) => (numeric ? Number(a) - Number(b) : a.localeCompare(b)));
  }

  readonly options = computed(() => {
    const cs = this.selectedSet()?.cards ?? [];
    return {
      types: this.uniq(cs.map((c) => c.type)),
      // sempre tutti e sei i colori, anche se il set selezionato ne ha meno (es. OP-01 non ha nero e giallo)
      colors: COLORS.map((c) => c.charAt(0).toUpperCase() + c.slice(1)),
      costs: this.uniq(cs.map((c) => c.cost), true),
      attrs: this.uniq(cs.flatMap((c) => c.attribute.split('/'))),
      counters: this.uniq(cs.map((c) => c.counter), true),
      rarities: this.uniq(cs.flatMap((c) => c.versions.map((v) => v.rarity))),
      archs: this.uniq(cs.flatMap((c) => c.subTypes.split(/[\/,]/))),
    };
  });

  readonly filtersActive = computed(
    () =>
      !!(this.fType().length || this.fColor().length || this.fCost().length || this.fAttr().length || this.fCounter().length || this.fRarity().length || this.fArch()),
  );

  resetFilters() {
    [this.fType, this.fColor, this.fCost, this.fAttr, this.fCounter, this.fRarity].forEach((f) => f.set([]));
    this.fArch.set('');
  }

  readonly cards = computed<Card[]>(() => {
    const set = this.selectedSet();
    if (!set) return [];
    const q = this.search().trim().toLowerCase();
    const f = this.filter();
    const col = this.store.collection();
    // più scelte nello stesso filtro si sommano (es. rosso o verde); filtri diversi si combinano
    const type = this.fType();
    const color = this.fColor().map((c) => c.toLowerCase());
    const cost = this.fCost();
    const attr = this.fAttr();
    const counter = this.fCounter();
    const rarity = this.fRarity();
    const arch = this.fArch().trim().toLowerCase();
    return set.cards
      .filter(
        (c) =>
          (!type.length || type.includes(c.type)) &&
          (!color.length || this.colors(c.color).some((x) => color.includes(x))) &&
          (!cost.length || cost.includes(c.cost)) &&
          (!attr.length || c.attribute.split('/').some((a) => attr.includes(a.trim()))) &&
          (!counter.length || counter.includes(c.counter)) &&
          (!arch || c.subTypes.toLowerCase().includes(arch)),
      )
      .map((c) => ({
        ...c,
        versions: c.versions.filter((v) => {
          const n = col[v.imageId] ?? 0;
          return (
            (f === 'all' || (f === 'owned' ? n > 0 : n === 0)) && (!rarity.length || rarity.includes(v.rarity))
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

  colors(c: string): string[] {
    return parseColors(c);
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
