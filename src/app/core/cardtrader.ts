import { SITE } from './site';

export const CT_BASE = 'https://www.cardtrader.com/it-IT';

/** aggiunge il codice di affiliazione a un indirizzo, con ? o & a seconda che ci siano già parametri */
export function withShareCode(url: string, code: string = SITE.cardtraderCode): string {
  if (!code) return url;
  return `${url}${url.includes('?') ? '&' : '?'}share_code=${encodeURIComponent(code)}`;
}

/** pagina CardTrader della carta (se si conosce il suo blueprint) altrimenti la pagina di One Piece, sempre col codice di affiliazione */
export function cardTraderUrl(blueprint?: number | null, code: string = SITE.cardtraderCode): string {
  return withShareCode(blueprint ? `${CT_BASE}/cards/${blueprint}` : `${CT_BASE}/one-piece`, code);
}
