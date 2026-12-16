import { Component } from '@angular/core';
import { Auth } from '../../core/auth';
import { TPipe } from '../../core/i18n/t.pipe';

/** Al posto delle sezioni personali (mazzi, wishlist, portafoglio) quando si sfoglia senza account. */
@Component({
  selector: 'app-login-required',
  imports: [TPipe],
  template: `
    <section class="box">
      <h2>{{ 'Accedi per usare questa sezione' | t }}</h2>
      <p>{{ 'Qui servono la tua collezione e i tuoi dati: accedi o registrati, è gratis.' | t }}</p>
      <button type="button" (click)="auth.openLogin()">{{ 'Accedi' | t }}</button>
    </section>
  `,
  styles: `
    .box { max-width: 460px; margin: 48px auto; padding: 24px; text-align: center; background: var(--panel); border: 1px solid var(--line); border-radius: 12px; }
    h2 { margin: 0 0 8px; font-size: 1.1rem; color: var(--gold); }
    p { margin: 0 0 16px; color: var(--muted); }
    button { font-weight: 700; color: #0f1220; background: var(--gold); border-color: var(--gold); }
  `,
})
export class LoginRequired {
  constructor(readonly auth: Auth) {}
}
