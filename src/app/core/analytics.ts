import { SITE } from './site';

export const BEACON_SRC = 'https://static.cloudflareinsights.com/beacon.min.js';

/**
 * Carica Cloudflare Web Analytics (senza cookie) solo se c'è il token e solo sull'indirizzo pubblico del sito.
 * Restituisce true se ha aggiunto lo script.
 */
export function loadAnalytics(
  doc: Document = document,
  host: string = location.hostname,
  token: string = SITE.analyticsToken,
  siteUrl: string = SITE.url,
): boolean {
  if (!token || host !== new URL(siteUrl).hostname || doc.querySelector(`script[src="${BEACON_SRC}"]`)) return false;
  const s = doc.createElement('script');
  s.type = 'module';
  s.src = BEACON_SRC;
  s.setAttribute('data-cf-beacon', JSON.stringify({ token }));
  doc.head.appendChild(s);
  return true;
}
