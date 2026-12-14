/** Regole ufficiali del formato. Aggiornare a mano quando Bandai pubblica una nuova lista.
 *  Fonte: https://en.onepiece-cardgame.com/news/restriction.html (in vigore dal 27/11/2026, controllata il 14/12/2026).
 *  I divieti valgono per il numero di carta, quindi anche per le versioni alternative. */
export const RULES_DATE = '27/11/2026';

export const BANNED: Record<string, string> = {
  'OP06-047': 'Charlotte Pudding',
  'OP03-040': 'Nami',
  'OP06-086': 'Gecko Moria',
  'ST10-001': 'Trafalgar Law',
  'OP06-116': 'Reject',
  'OP14-020': 'Dracule Mihawk',
};

/** coppie che non possono stare nello stesso mazzo */
export const BANNED_PAIRS: [string, string][] = [
  ['OP07-115', 'EB04-058'],
  ['OP11-040', 'OP11-067'],
  ['OP11-040', 'OP08-069'],
  ['EB05-001', 'OP13-001'],
  ['EB05-001', 'OP01-002'],
];

/** carte senza limite di copie */
export const UNLIMITED = new Set(['OP16-042', 'OP18-093']);

/** carte con limite ridotto (nessuna al momento) */
export const RESTRICTED: Record<string, number> = {};

export const copyLimit = (code: string): number => (UNLIMITED.has(code) ? Infinity : (RESTRICTED[code] ?? 4));
