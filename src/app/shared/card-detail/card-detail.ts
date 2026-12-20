import { Component, HostListener, computed, effect, signal } from '@angular/core';
import { CardView } from '../../core/card-view';
import { TPipe } from '../../core/i18n/t.pipe';
import { CardUsage, Card, Version } from '../../core/models';
import { Store } from '../../core/store';

/** Modale di dettaglio carta: versioni, dati e uso nelle liste dei tornei. */
@Component({
  selector: 'app-card-detail',
  imports: [TPipe],
  templateUrl: './card-detail.html',
  styleUrl: './card-detail.css',
})
export class CardDetail {
  readonly picked = signal<string | null>(null);
  readonly usage = signal<CardUsage | null>(null);
  readonly usageFailed = signal(false);

  readonly card = computed<Card | null>(() => {
    const code = this.view.code();
    if (!code) return null;
    for (const s of this.store.sets()) {
      const c = s.cards.find((x) => x.code.toUpperCase() === code);
      if (c) return c;
    }
    return null;
  });

  readonly version = computed<Version | null>(() => {
    const c = this.card();
    return c ? (c.versions.find((v) => v.imageId === this.picked()) ?? c.versions[0] ?? null) : null;
  });

  constructor(readonly view: CardView, readonly store: Store) {
    effect(() => {
      const code = this.view.code();
      this.picked.set(null);
      this.usage.set(null);
      this.usageFailed.set(false);
      if (!code) return;
      this.store.cardUsage(code).then(
        (u) => this.usage.update((cur) => (this.view.code() === code ? u : cur)),
        () => this.usageFailed.set(true),
      );
    });
  }

  @HostListener('document:keydown.escape')
  close() {
    if (this.view.code()) this.view.close();
  }

  image(code: string): string {
    return this.store.imageByCode().get(code) ?? '';
  }

  openLeader(code: string) {
    this.view.open(code);
  }
}
