import { Component, ElementRef, OnDestroy, computed, effect, signal, viewChild } from '@angular/core';
import { Auth } from '../../core/auth';
import { I18n, LANGUAGES } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';
import { showCaptcha } from '../../core/turnstile';

@Component({
  selector: 'app-login',
  imports: [TPipe],
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login implements OnDestroy {
  readonly mode = signal<'in' | 'up' | 'forgot'>('in');
  readonly email = signal('');
  readonly pw = signal('');
  readonly pw2 = signal('');
  readonly busy = signal(false);
  readonly error = signal('');
  readonly info = signal('');
  readonly resetting = computed(() => !!this.auth.recovery());

  readonly languages = LANGUAGES;

  /** CAPTCHA (Cloudflare Turnstile) nel modulo, se il sito ha la chiave pubblica */
  readonly captcha = signal<string | null>(null);
  private readonly cf = viewChild<ElementRef<HTMLElement>>('cf');
  private widget: { reset(): void; remove(): void } | null = null;
  private rendered: HTMLElement | null = null;

  constructor(readonly auth: Auth, readonly i18n: I18n) {
    effect(() => {
      const el = this.cf()?.nativeElement ?? null;
      const key = this.auth.captchaKey();
      if (!el || !key || el === this.rendered) return;
      this.rendered = el;
      showCaptcha(el, key, (t) => this.captcha.set(t)).then(
        (w) => (this.widget = w),
        () => this.error.set('Verifica anti-robot non disponibile: riprova più tardi.'),
      );
    });
  }

  ngOnDestroy() {
    this.widget?.remove();
  }

  go(m: 'in' | 'up' | 'forgot') {
    this.mode.set(m);
    this.error.set('');
    this.info.set('');
    this.auth.flash.set(null);
  }

  private mailOk() {
    return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(this.email().trim());
  }

  async submit(ev: Event) {
    ev.preventDefault();
    if (this.busy()) return;
    this.error.set('');
    this.info.set('');
    this.auth.flash.set(null);
    const email = this.email().trim();
    try {
      if (this.resetting()) {
        if (this.pw().length < 8) return this.error.set('La password deve avere almeno 8 caratteri.');
        if (this.pw() !== this.pw2()) return this.error.set('Le due password non coincidono.');
        this.busy.set(true);
        await this.auth.setNewPassword(this.pw());
        return;
      }
      if (!this.mailOk()) return this.error.set('Inserisci un indirizzo email valido.');
      if (this.auth.captchaKey() && !this.captcha()) return this.error.set('Completa la verifica anti-robot.');
      this.busy.set(true);
      if (this.mode() === 'forgot') {
        await this.auth.recover(email, this.captcha());
        this.info.set('Se l\'indirizzo è registrato, riceverai un\'email con il link per scegliere una nuova password.');
      } else if (this.mode() === 'up') {
        if (this.pw().length < 8) return this.error.set('La password deve avere almeno 8 caratteri.');
        if (this.pw() !== this.pw2()) return this.error.set('Le due password non coincidono.');
        const logged = await this.auth.signUp(email, this.pw(), this.captcha());
        if (!logged) {
          this.info.set('Ti abbiamo inviato un\'email: apri il link per confermare l\'indirizzo, poi accedi.');
          this.mode.set('in');
          this.pw.set('');
          this.pw2.set('');
        }
      } else {
        if (!this.pw()) return this.error.set('Inserisci la password.');
        await this.auth.signIn(email, this.pw(), this.captcha());
      }
    } catch (e) {
      this.error.set((e as Error).message);
    } finally {
      this.widget?.reset(); // il token vale una sola volta
      this.busy.set(false);
    }
  }
}
