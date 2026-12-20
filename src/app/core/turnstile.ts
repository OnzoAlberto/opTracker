/** Cloudflare Turnstile (CAPTCHA): script caricato solo quando serve, cioè se il sito ha una chiave pubblica configurata. */

const SRC = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit';

interface TurnstileApi {
  render(el: HTMLElement, opts: { sitekey: string; theme?: string; callback: (t: string) => void; 'expired-callback': () => void; 'error-callback': () => void }): string;
  reset(id: string): void;
  remove(id: string): void;
}

declare global {
  interface Window {
    turnstile?: TurnstileApi;
  }
}

let loading: Promise<TurnstileApi> | null = null;

function load(): Promise<TurnstileApi> {
  if (window.turnstile) return Promise.resolve(window.turnstile);
  loading ??= new Promise<TurnstileApi>((resolve, reject) => {
    const s = document.createElement('script');
    s.src = SRC;
    s.async = true;
    s.onload = () => (window.turnstile ? resolve(window.turnstile) : reject(new Error('turnstile')));
    s.onerror = () => {
      loading = null;
      reject(new Error('turnstile'));
    };
    document.head.appendChild(s);
  });
  return loading;
}

/** corpo da aggiungere alle richieste di accesso di Supabase quando il CAPTCHA è attivo */
export function captchaBody(token: string | null | undefined): Record<string, unknown> {
  return token ? { gotrue_meta_security: { captcha_token: token } } : {};
}

/** mostra il CAPTCHA in `el`; `onToken` riceve il token (o null se scade o dà errore). Restituisce una funzione per azzerarlo dopo l'uso. */
export async function showCaptcha(el: HTMLElement, siteKey: string, onToken: (t: string | null) => void): Promise<{ reset(): void; remove(): void }> {
  const api = await load();
  const id = api.render(el, { sitekey: siteKey, theme: 'dark', callback: (t) => onToken(t), 'expired-callback': () => onToken(null), 'error-callback': () => onToken(null) });
  return {
    reset: () => {
      onToken(null);
      api.reset(id);
    },
    remove: () => api.remove(id),
  };
}
