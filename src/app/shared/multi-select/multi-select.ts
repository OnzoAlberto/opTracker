import { Component, computed, input, model, signal } from '@angular/core';
import { TPipe } from '../../core/i18n/t.pipe';

/** Filtro a scelta multipla: un menu con caselle da spuntare (le scelte dello stesso filtro si sommano). */
@Component({
  selector: 'app-multi-select',
  imports: [TPipe],
  styleUrl: './multi-select.css',
  templateUrl: './multi-select.html',
})
export class MultiSelect {
  /** nome del filtro, già tradotto (es. "Colore") */
  readonly label = input.required<string>();
  /** testo quando non c'è nessuna scelta (es. "Colore: tutti") */
  readonly empty = input.required<string>();
  readonly options = input<string[]>([]);
  readonly value = model<string[]>([]);
  readonly open = signal(false);

  readonly summary = computed(() => {
    const v = this.value();
    if (!v.length) return this.empty();
    return v.length <= 2 ? `${this.label()}: ${v.join(', ')}` : `${this.label()}: ${v.length}`;
  });

  toggle(option: string) {
    const v = this.value();
    this.value.set(v.includes(option) ? v.filter((x) => x !== option) : [...v, option]);
  }

  clear() {
    this.value.set([]);
  }
}
