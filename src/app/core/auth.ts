import { Injectable, computed, signal } from '@angular/core';
import { captchaBody } from './turnstile';

interface Session {
  access_token: string;
  refresh_token: string;
  expires_at: number; // secondi unix
  email: string;
}

/** collegamento con lo store: evita dipendenze circolari */
export const authHook = {
  token: async (): Promise<string | null> => null,
  unauthorized: (): void => {},
};

const KEY = 'optcg.session';

function readStored(): Session | null {
  try {
    const s = JSON.parse(localStorage.getItem(KEY) ?? 'null') as Session | null;
    return s?.access_token && s.refresh_token ? s : null;
  } catch {
    return null;
  }
}

function friendly(raw: string): string {
  const m = raw.toLowerCase();
  if (m.includes('invalid login')) return 'Email o password errate.';
  if (m.includes('email not confirmed')) return 'Email non ancora confermata: apri il link che ti abbiamo inviato.';
  if (m.includes('password should be') || m.includes('weak')) return 'Password troppo debole: usa almeno 8 caratteri.';
  if (m.includes('rate limit') || m.includes('too many') || m.includes('security purposes')) return 'Troppi tentativi: riprova tra qualche minuto.';
  if (m.includes('same password')) return 'La nuova password deve essere diversa dalla precedente.';
  if (m.includes('valid email') || m.includes('invalid email')) return 'Indirizzo email non valido.';
  if (m.includes('expired') || m.includes('invalid') && m.includes('token')) return 'Il link è scaduto o non è valido: richiedine uno nuovo.';
  return 'Operazione non riuscita. Riprova.';
}

@Injectable({ providedIn: 'root' })
export class Auth {
  readonly ready = signal(false);
  readonly enabled = signal(false);
  readonly session = signal<Session | null>(null);
  /** token temporaneo del link "password dimenticata" */
  readonly recovery = signal<string | null>(null);
  /** chiave pubblica del CAPTCHA (vuota = nessun CAPTCHA) */
  readonly captchaKey = signal('');
  readonly flash = signal<{ kind: 'ok' | 'err'; text: string } | null>(null);

  private url = '';
  private anon = '';
  private refreshing: Promise<boolean> | null = null;

  /** chi è collegato: null = serve il login; 'local' = login non attivo sul server */
  readonly identity = computed(() => {
    if (!this.enabled()) return 'local';
    return this.session() && !this.recovery() ? this.session()!.email || 'utente' : null;
  });
  /** senza account: l'app si può sfogliare in sola lettura finché non serve accedere */
  readonly isGuest = computed(() => this.ready() && this.enabled() && this.identity() === null);
  /** schermata di accesso aperta (con "Accedi", per una modifica, o da un link ricevuto per email) */
  readonly loginOpen = signal(false);
  readonly showLogin = computed(() => this.isGuest() && (this.loginOpen() || !!this.recovery() || !!this.flash()));

  /** apre la schermata di accesso, con un messaggio opzionale */
  openLogin(message?: string) {
    this.flash.set(message ? { kind: 'ok', text: message } : null);
    this.loginOpen.set(true);
  }

  /** torna a sfogliare senza account */
  closeLogin() {
    this.flash.set(null);
    this.loginOpen.set(false);
  }

  constructor() {
    authHook.token = () => this.accessToken();
    authHook.unauthorized = () => this.clear('Sessione scaduta: accedi di nuovo.');
    void this.load();
  }

  private async load() {
    try {
      const r = await fetch('/api/auth/config');
      const c = (await r.json()) as { enabled: boolean; url: string; anonKey: string; captchaSiteKey?: string };
      this.url = c.url;
      this.anon = c.anonKey;
      this.enabled.set(!!c.enabled);
      this.captchaKey.set(c.captchaSiteKey ?? '');
      if (c.enabled) {
        this.session.set(readStored());
        this.readHash();
      }
    } catch {
      // backend spento: lo store ritenta da solo
      setTimeout(() => void this.load(), 2000);
      return;
    }
    this.ready.set(true);
  }

  /** gestisce i link ricevuti per email (conferma registrazione, password dimenticata) */
  private readHash() {
    const h = location.hash.replace(/^#/, '');
    if (!h.includes('access_token') && !h.includes('error')) return;
    const p = new URLSearchParams(h);
    history.replaceState(null, '', location.pathname + location.search);
    const err = p.get('error_description') ?? p.get('error');
    if (err) {
      this.flash.set({ kind: 'err', text: friendly(err.replace(/\+/g, ' ')) });
      return;
    }
    const token = p.get('access_token')!;
    const refresh = p.get('refresh_token') ?? '';
    const exp = Number(p.get('expires_at')) || Math.floor(Date.now() / 1000) + (Number(p.get('expires_in')) || 3600);
    if (p.get('type') === 'recovery') {
      this.session.set({ access_token: token, refresh_token: refresh, expires_at: exp, email: '' });
      this.recovery.set(token);
    } else {
      void this.adopt({ access_token: token, refresh_token: refresh, expires_at: exp, email: '' });
    }
  }

  private async post(path: string, body: unknown, token?: string, method = 'POST') {
    const res = await fetch(this.url + path, {
      method,
      headers: { 'content-type': 'application/json', apikey: this.anon, ...(token ? { Authorization: 'Bearer ' + token } : {}) },
      body: JSON.stringify(body),
    });
    const j = (await res.json().catch(() => ({}))) as Record<string, unknown>;
    if (!res.ok) {
      const raw = String(j['error_description'] ?? j['msg'] ?? j['message'] ?? j['error'] ?? '');
      throw new Error(friendly(raw));
    }
    return j;
  }

  private async adopt(s: Session) {
    if (!s.email) {
      try {
        const r = await fetch(this.url + '/auth/v1/user', { headers: { apikey: this.anon, Authorization: 'Bearer ' + s.access_token } });
        s.email = ((await r.json()) as { email?: string }).email ?? '';
      } catch {
        /* resta senza email */
      }
    }
    this.store(s);
    this.session.set(s);
    this.loginOpen.set(false);
  }

  private fromResponse(j: Record<string, unknown>): Session {
    const user = j['user'] as { email?: string } | undefined;
    return {
      access_token: String(j['access_token']),
      refresh_token: String(j['refresh_token'] ?? ''),
      expires_at: Number(j['expires_at']) || Math.floor(Date.now() / 1000) + Number(j['expires_in'] ?? 3600),
      email: user?.email ?? '',
    };
  }

  private store(s: Session | null) {
    try {
      if (s) localStorage.setItem(KEY, JSON.stringify(s));
      else localStorage.removeItem(KEY);
    } catch {
      /* storage non disponibile */
    }
  }

  async signIn(email: string, password: string, captcha?: string | null) {
    const j = await this.post('/auth/v1/token?grant_type=password', { email, password, ...captchaBody(captcha) });
    this.flash.set(null);
    await this.adopt(this.fromResponse(j));
  }

  /** true = già collegato, false = serve confermare l'email */
  async signUp(email: string, password: string, captcha?: string | null): Promise<boolean> {
    const j = await this.post('/auth/v1/signup?redirect_to=' + encodeURIComponent(location.origin), { email, password, ...captchaBody(captcha) });
    if (j['access_token']) {
      await this.adopt(this.fromResponse(j));
      return true;
    }
    return false;
  }

  /** accesso con Google: Supabase gestisce tutto e torna qui con il token nell'indirizzo */
  signInWithGoogle() {
    location.href = this.url + '/auth/v1/authorize?provider=google&redirect_to=' + encodeURIComponent(location.origin);
  }

  async recover(email: string, captcha?: string | null) {
    await this.post('/auth/v1/recover?redirect_to=' + encodeURIComponent(location.origin), { email, ...captchaBody(captcha) });
  }

  async setNewPassword(password: string) {
    const token = this.recovery();
    if (!token) throw new Error('Il link è scaduto o non è valido: richiedine uno nuovo.');
    const j = await this.post('/auth/v1/user', { password }, token, 'PUT');
    const s = this.session()!;
    s.email = String(j['email'] ?? s.email);
    this.recovery.set(null);
    this.store(s);
    this.session.set({ ...s });
    this.flash.set({ kind: 'ok', text: 'Password aggiornata.' });
  }

  async signOut() {
    const t = this.session()?.access_token;
    if (t && this.url) {
      try {
        await fetch(this.url + '/auth/v1/logout', { method: 'POST', headers: { apikey: this.anon, Authorization: 'Bearer ' + t } });
      } catch {
        /* esco comunque in locale */
      }
    }
    this.clear();
  }

  private clear(message?: string) {
    this.store(null);
    this.recovery.set(null);
    this.session.set(null);
    this.loginOpen.set(false);
    this.flash.set(message ? { kind: 'err', text: message } : null);
  }

  /** token valido; lo rinnova se sta per scadere */
  async accessToken(): Promise<string | null> {
    const s = this.session();
    if (!s || this.recovery()) return null;
    if (s.expires_at - 60 > Date.now() / 1000) return s.access_token;
    this.refreshing ??= this.refresh().finally(() => (this.refreshing = null));
    return (await this.refreshing) ? this.session()!.access_token : null;
  }

  private async refresh(): Promise<boolean> {
    const s = this.session();
    if (!s?.refresh_token) return false;
    try {
      const j = await this.post('/auth/v1/token?grant_type=refresh_token', { refresh_token: s.refresh_token });
      const n = this.fromResponse(j);
      n.email = n.email || s.email;
      this.store(n);
      this.session.set(n);
      return true;
    } catch {
      return false;
    }
  }
}
