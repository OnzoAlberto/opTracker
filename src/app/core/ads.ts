import { Injectable, signal } from '@angular/core';
import { SITE } from './site';

export const ADS_SRC = 'https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js';
const KEY = 'ads-consent';

export type AdsConsent = 'yes' | 'no' | null;

/** la pubblicità si mostra solo con ID validi e sull'indirizzo pubblico del sito */
export function adsEnabled(
  host: string = location.hostname,
  client: string = SITE.adsenseClient,
  slot: string = SITE.adsenseSlot,
  siteUrl: string = SITE.url,
): boolean {
  return /^ca-pub-\d{10,20}$/.test(client) && /^\d{6,20}$/.test(slot) && host === new URL(siteUrl).hostname;
}

/** carica lo script AdSense (una volta sola); da chiamare solo dopo il consenso. True se l'ha aggiunto. */
export function loadAdSense(doc: Document = document, client: string = SITE.adsenseClient): boolean {
  if (doc.querySelector(`script[src^="${ADS_SRC}"]`)) return false;
  const s = doc.createElement('script');
  s.async = true;
  s.crossOrigin = 'anonymous';
  s.src = `${ADS_SRC}?client=${encodeURIComponent(client)}`;
  doc.head.appendChild(s);
  return true;
}

function read(): AdsConsent {
  try {
    const v = localStorage.getItem(KEY);
    return v === 'yes' || v === 'no' ? v : null;
  } catch {
    return null;
  }
}

/** scelta dell'utente sulla pubblicità: salvata nel browser, modificabile dal piè di pagina */
@Injectable({ providedIn: 'root' })
export class Ads {
  readonly enabled = adsEnabled();
  readonly consent = signal<AdsConsent>(read());

  accept(): void { this.set('yes'); }
  decline(): void { this.set('no'); }
  /** riapre la scelta */
  reset(): void { this.set(null); }

  private set(v: AdsConsent): void {
    this.consent.set(v);
    try {
      if (v) localStorage.setItem(KEY, v);
      else localStorage.removeItem(KEY);
    } catch { /* archiviazione non disponibile: vale solo per questa visita */ }
  }
}
