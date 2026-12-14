import { Component, computed, signal } from '@angular/core';
import { Auth } from './core/auth';
import { Store } from './core/store';
import { Collection } from './features/collection/collection';
import { Decks } from './features/decks/decks';
import { Login } from './features/login/login';
import { Portfolio } from './features/portfolio/portfolio';
import { Top } from './features/top/top';
import { Wishlist } from './features/wishlist/wishlist';
import { Toasts } from './shared/toasts';

@Component({
  selector: 'app-root',
  imports: [Collection, Decks, Top, Wishlist, Portfolio, Login, Toasts],
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  readonly menuOpen = signal(false);
  readonly view = signal<'collection' | 'decks' | 'top' | 'wishlist' | 'portfolio'>('collection');
  readonly busy = signal(false);

  constructor(readonly store: Store, readonly auth: Auth) {}

  readonly totalCopies = computed(() =>
    Object.values(this.store.collection()).reduce((a, b) => a + b, 0),
  );

  go(v: 'collection' | 'decks' | 'top' | 'wishlist' | 'portfolio') {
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
}
