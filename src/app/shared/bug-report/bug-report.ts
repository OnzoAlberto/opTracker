import { Component, HostListener, computed, inject, output, signal } from '@angular/core';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';
import { SITE } from '../../core/site';
import { Store } from '../../core/store';

export type ReportKind = 'bug' | 'idea';

export const MIN_LEN = 10;
const MAX_LEN = 1500;

/** testo della segnalazione: descrizione più qualche dato tecnico utile (mai email o dati personali) */
export function reportBody(message: string, ctx: { page: string; lang: string; browser: string }): string {
  return `${message.trim().slice(0, MAX_LEN)}\n\n---\nPage: ${ctx.page}\nLanguage: ${ctx.lang}\nBrowser: ${ctx.browser}`;
}

export function reportLink(kind: ReportKind, body: string): string {
  const subject = `${kind === 'bug' ? '[Bug]' : '[Idea]'} ${SITE.name}`;
  return `mailto:${SITE.contactEmail}?subject=${encodeURIComponent(subject)}&body=${encodeURIComponent(body)}`;
}

/** Segnalazione di un problema o di un'idea: prepara una mail all'indirizzo di contatto (nessun dato lascia il sito finché non la invii tu). */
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
  readonly email = SITE.contactEmail;
  readonly min = MIN_LEN;

  readonly ctx = {
    page: typeof location === 'undefined' ? '' : location.pathname + location.search,
    lang: this.i18n.lang(),
    browser: typeof navigator === 'undefined' ? '' : navigator.userAgent,
  };

  readonly valid = computed(() => this.message().trim().length >= MIN_LEN);
  readonly body = computed(() => reportBody(this.message(), this.ctx));
  readonly link = computed(() => reportLink(this.kind(), this.body()));

  @HostListener('document:keydown.escape')
  close() {
    this.closed.emit();
  }

  async copy() {
    await this.store.copyText(this.body());
    this.store.notify(this.i18n.t('Testo copiato.'));
  }
}
