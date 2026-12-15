import { Component, HostListener, computed, output, signal } from '@angular/core';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';
import { SITE } from '../../core/site';
import { Store } from '../../core/store';

/** Conferma ed esecuzione dell'eliminazione dell'account (richiede di riscrivere la propria email). */
@Component({
  selector: 'app-delete-account',
  imports: [TPipe],
  templateUrl: './delete-account.html',
  styleUrl: './delete-account.css',
})
export class DeleteAccount {
  readonly closed = output<void>();
  readonly typed = signal('');
  readonly busy = signal(false);

  readonly email = computed(() => this.store.me().email ?? '');
  readonly confirmed = computed(() => !!this.email() && this.typed().trim().toLowerCase() === this.email().toLowerCase());

  constructor(readonly store: Store, private readonly i18n: I18n) {}

  @HostListener('document:keydown.escape')
  close() {
    if (!this.busy()) this.closed.emit();
  }

  async confirm() {
    if (!this.confirmed() || this.busy()) return;
    this.busy.set(true);
    try {
      const r = await this.store.deleteAccount();
      this.store.notify(
        r.accountDeleted
          ? this.i18n.t('Account eliminato.')
          : this.i18n.t("Dati eliminati. Per rimuovere anche l'accesso scrivi a {mail}.", { mail: SITE.contactEmail }),
      );
      this.closed.emit();
    } catch (e) {
      this.store.notify(this.i18n.t('Eliminazione non riuscita: {err}', { err: (e as Error).message }), 'err');
      this.busy.set(false);
    }
  }
}
