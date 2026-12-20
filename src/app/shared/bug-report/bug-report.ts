import { Component, HostListener, computed, inject, output, signal } from '@angular/core';
import { call, json } from '../../core/api';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';
import { Store } from '../../core/store';

export type ReportKind = 'bug' | 'idea';

export const MIN_LEN = 3;
const MAX_LEN = 2000;

/** dati inviati: descrizione, eventuale email di risposta e qualche dato tecnico (mai dati personali presi in automatico) */
export function reportPayload(kind: ReportKind, message: string, contact: string, ctx: { page: string; lang: string; browser: string }) {
  return {
    kind,
    message: message.trim().slice(0, MAX_LEN),
    contact: contact.trim().slice(0, 200),
    page: ctx.page.slice(0, 300),
    lang: ctx.lang.slice(0, 16),
    browser: ctx.browser.slice(0, 300),
  };
}

/** Segnalazione di un problema o di un'idea: arriva direttamente al titolare, senza passare dalla posta dell'utente. */
@Component({
  selector: 'app-bug-report',
  imports: [TPipe],
  templateUrl: './bug-report.html',
  styleUrl: './bug-report.css',
})
export class BugReport {
  private readonly i18n = inject(I18n);
  private readonly store = inject(Store);
  readonly closed = output<void>();
  readonly kind = signal<ReportKind>('bug');
  readonly message = signal('');
  readonly contact = signal('');
  readonly busy = signal(false);
  readonly error = signal('');

  readonly ctx = {
    page: typeof location === 'undefined' ? '' : location.pathname + location.search,
    lang: this.i18n.lang(),
    browser: typeof navigator === 'undefined' ? '' : navigator.userAgent,
  };

  readonly valid = computed(() => this.message().trim().length >= MIN_LEN);

  @HostListener('document:keydown.escape')
  close() {
    this.closed.emit();
  }

  async send() {
    if (!this.valid() || this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      await call('reports', json('POST', reportPayload(this.kind(), this.message(), this.contact(), this.ctx)));
      this.store.notify(this.i18n.t('Grazie! Segnalazione inviata.'));
      this.closed.emit();
    } catch (e) {
      this.error.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }
}
