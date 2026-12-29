import { Component, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { loadAnalytics } from './core/analytics';
import { Auth } from './core/auth';
import { Pwa, registerServiceWorker } from './core/pwa';
import { I18n, LANGUAGES } from './core/i18n/i18n';
import { TPipe } from './core/i18n/t.pipe';
import { Store } from './core/store';
import { viewOf } from './app.routes';
import { Landing } from './features/landing/landing';
import { DeleteAccount } from './shared/delete-account/delete-account';
import { CardDetail } from './shared/card-detail/card-detail';
import { AdSlot } from './shared/ad-slot/ad-slot';
import { Footer } from './shared/footer/footer';
import { LoginRequired } from './shared/login-required/login-required';
import { Toasts } from './shared/toasts';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, Landing, CardDetail, Toasts, AdSlot, Footer, DeleteAccount, LoginRequired, TPipe],
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  readonly menuOpen = signal(false);
  readonly deleteOpen = signal(false);
  private readonly router = inject(Router);
  /** sezione attiva, ricavata dalla route */
  readonly view = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map(() => viewOf(this.router.url)),
    ),
    { initialValue: viewOf(this.router.url) },
  );
  readonly busy = signal(false);
  readonly moreOpen = signal(false);
  private alertShown = false;

  readonly languages = LANGUAGES;

  /** da ospite si vedono catalogo e top deck; le sezioni personali chiedono l'accesso */
  readonly locked = computed(() => this.auth.isGuest() && !['tiers', 'collection', 'top', 'calendar'].includes(this.view()));

  constructor(readonly store: Store, readonly auth: Auth, readonly i18n: I18n, readonly pwa: Pwa) {
    // cambiando sezione si chiude il menu di navigazione su telefono
    effect(() => {
      this.view();
      this.moreOpen.set(false);
    });
    // all'apertura avvisa una volta sola se qualche carta della wishlist è sotto la soglia
    effect(() => {
      const n = this.store.alertHits().length;
      if (!this.store.loaded() || n === 0 || this.alertShown) return;
      this.alertShown = true;
      this.store.notify(this.i18n.t('{n} carte della wishlist sono sotto la tua soglia di prezzo.', { n }), 'info', 'alerts');
    });
    loadAnalytics();
    registerServiceWorker();
  }

  readonly totalCopies = computed(() =>
    Object.values(this.store.collection()).reduce((a, b) => a + b, 0),
  );

  updated(): string {
    const u = this.store.meta().updatedAt;
    return u ? new Date(u).toLocaleDateString(this.i18n.locale()) : '';
  }

  goAdmin() {
    this.menuOpen.set(false);
    void this.router.navigate(['/admin']);
  }

  async importApi() {
    this.busy.set(true);
    this.store.notify(this.i18n.t('Aggiorno il catalogo…'), 'info', 'work');
    try {
      const r = await this.store.importFromApi();
      const det = Object.entries(r.counts ?? {}).map(([k, v]) => `${k.replace('all', '').replace('Cards', '')} ${v}`).join(', ');
      this.store.notify(
        this.i18n.t('Catalogo aggiornato: {n} versioni ({det}).', { n: r.count, det }) +
          (r.errors?.length ? ' ' + this.i18n.t('Errori: {err}', { err: r.errors.join(' | ') }) : ''),
        'ok',
        'work',
      );
    } catch (e) {
      this.store.notify(this.i18n.t('Import automatico non riuscito ({err}). Scarica i JSON da optcgapi.com e caricali con "Carica JSON".', { err: (e as Error).message }), 'err', 'work');
    } finally {
      this.busy.set(false);
    }
  }

  async syncPrices() {
    this.busy.set(true);
    this.store.notify(this.i18n.t('Aggiorno i prezzi da CardTrader…'), 'info', 'work');
    try {
      const r = await this.store.syncCardTrader();
      const p = { n: r.matched, cards: r.blueprints, none: r.noCode, issues: r.issues ?? 0 };
      this.store.notify(
        r.matched > 0
          ? this.i18n.t('Prezzi CardTrader aggiornati: {n} versioni con prezzo ({cards} carte lette).', p) +
              (r.noCode ? ' ' + this.i18n.t('{none} senza codice riconosciuto.', p) : '') +
              (r.issues ? ' ' + this.i18n.t('{issues} da controllare.', p) : '')
          : this.i18n.t('Nessun prezzo abbinato ({cards} carte lette, {none} senza codice riconosciuto).', p),
        'ok',
        'work',
      );
    } catch (e) {
      this.store.notify(this.i18n.t('Prezzi CardTrader non aggiornati: {err}', { err: (e as Error).message }), 'err', 'work');
    } finally {
      this.busy.set(false);
    }
  }

  /** scarica il rapporto dell'ultima sincronizzazione prezzi come file di testo */
  async downloadPriceAudit() {
    try {
      const url = URL.createObjectURL(new Blob([await this.store.priceAuditText()], { type: 'text/plain' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = 'anomalie-prezzi.txt';
      a.click();
      URL.revokeObjectURL(url);
    } catch (e) {
      this.store.notify((e as Error).message, 'err');
    }
  }

  async importFiles(ev: Event) {
    const input = ev.target as HTMLInputElement;
    if (!input.files?.length) return;
    try {
      const n = await this.store.importFromFiles(input.files);
      this.store.notify(this.i18n.t('Catalogo aggiornato: {n} versioni di carte.', { n }));
    } catch (e) {
      this.store.notify(this.i18n.t('File non valido: {err}', { err: (e as Error).message }), 'err');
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
