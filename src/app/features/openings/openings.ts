import { Component, computed, signal } from '@angular/core';
import { openingStats } from '../../core/openings';
import { Opening } from '../../core/models';
import { Store } from '../../core/store';
import { TPipe } from '../../core/i18n/t.pipe';

const today = () => new Date().toISOString().slice(0, 10);

@Component({
  selector: 'app-openings',
  imports: [TPipe],
  templateUrl: './openings.html',
  styleUrl: './openings.css',
})
export class Openings {
  readonly date = signal(today());
  readonly set = signal('');
  readonly packs = signal(1);
  readonly spent = signal(0);
  readonly note = signal('');
  readonly busy = signal(false);

  constructor(readonly store: Store) {}

  readonly list = computed(() => [...this.store.openings()].sort((a, b) => b.date.localeCompare(a.date)));
  readonly stats = computed(() => openingStats(this.store.openings()));
  readonly valid = computed(() => !!this.set() && this.packs() >= 1 && this.packs() <= 1000 && !!this.date());

  num(e: Event): number {
    return Math.max(0, Number((e.target as HTMLInputElement).value) || 0);
  }

  async add() {
    if (!this.valid() || this.busy()) return;
    const o: Opening = {
      id: crypto.randomUUID(),
      date: this.date(),
      set: this.set(),
      packs: Math.floor(this.packs()),
      spent: this.spent(),
      note: this.note().trim(),
    };
    this.busy.set(true);
    try {
      await this.store.saveOpening(o);
      this.note.set('');
      this.packs.set(1);
      this.spent.set(0);
    } catch (e) {
      this.store.notify((e as Error).message, 'err');
    } finally {
      this.busy.set(false);
    }
  }

  async remove(o: Opening) {
    try {
      await this.store.deleteOpening(o.id);
    } catch (e) {
      this.store.notify((e as Error).message, 'err');
    }
  }
}
