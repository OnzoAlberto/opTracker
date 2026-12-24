import { RawCard } from './models';

const RARITY_ORDER = ['L', 'C', 'UC', 'R', 'SR', 'SEC', 'SP', 'TR', 'P', 'PR'];
export const rarityRank = (r: string) => {
  const i = RARITY_ORDER.indexOf(r.toUpperCase());
  return i < 0 ? 99 : i;
};

export const USD_EUR = 0.86;

/** i sei colori del gioco, nell'ordine usato nelle carte */
export const COLORS = ['red', 'green', 'blue', 'purple', 'black', 'yellow'];

/** colori di una carta: il catalogo scrive i doppi colori con lo spazio ("Green Red") o con la barra; valori non validi o vuoti vengono ignorati */
export const parseColors = (s: string | null | undefined): string[] =>
  [...new Set((s ?? '').toLowerCase().split(/[\s/,]+/))].filter((c) => COLORS.includes(c));
export const natural = (a: string, b: string) => a.localeCompare(b, 'en', { numeric: true });
const setOrder = ['OP', 'EB', 'PRB', 'ST', 'P'];
export const prefixRank = (key: string) => {
  const i = setOrder.indexOf(key.replace(/\d+$/, ''));
  return i === -1 ? 99 : i;
};

const isBaseId = (id: string) => !/_[a-z]+\d+$/i.test(id);
const normName = (n: string) => n.toLowerCase().replace(/[^a-z0-9]/g, '');
const prefixOf = (r: RawCard) => (r.card_set_id ?? '').split('-')[0].toUpperCase();

/** Assegna ogni versione al set di uscita (SP, ristampe PRB, alt art dei mazzi), le carte base restano nel set del codice. */
export function releaseKeyer(rows: RawCard[]) {
  const cnt = new Map<string, Map<string, number>>();
  const homeNames = new Map<string, Set<string>>();
  const label = new Map<string, Map<string, number>>();
  for (const r of rows) {
    if (!isBaseId(r.card_image_id ?? '')) continue;
    const n = normName(r.set_name ?? '');
    const p = prefixOf(r);
    const c = cnt.get(n) ?? cnt.set(n, new Map()).get(n)!;
    c.set(p, (c.get(p) ?? 0) + 1);
    (homeNames.get(p) ?? homeNames.set(p, new Set()).get(p)!).add(n);
  }
  const keyByName = new Map<string, string | null>();
  const resolve = (raw: string): string | null => {
    const n = normName(raw);
    if (keyByName.has(n)) return keyByName.get(n)!;
    let k: string | null = null;
    if (n === 'premiumboosterthebest') k = 'PRB01';
    else if (n === 'premiumboosterthebestvol2') k = 'PRB02';
    else if (/promo/i.test(raw)) k = 'P';
    else if (/Three Brothers/i.test(raw)) k = 'ST13';
    else if (/Three Captains/i.test(raw)) k = 'ST10';
    else if (/Gear 5/i.test(raw)) k = 'ST21';
    else if (/Luffy & Ace/i.test(raw)) k = 'ST30';
    else {
      const m = raw.match(/^Starter Deck (\d+)/i) ?? raw.match(/^(OP|EB)(\d+)/i);
      if (m) k = m.length === 2 ? 'ST' + m[1].padStart(2, '0') : m[1].toUpperCase() + m[2].padStart(2, '0');
      else {
        const c = cnt.get(n);
        if (c) k = [...c.entries()].sort((a, b) => b[1] - a[1])[0][0];
      }
    }
    keyByName.set(n, k);
    return k;
  };
  const keyOf = (r: RawCard): string => {
    const p = prefixOf(r);
    if (isBaseId(r.card_image_id ?? '')) return p;
    // il catalogo scrive a volte "OP18: Nome" su una ristampa di un'altra carta (es. OP11-009_r1): resta nel set del suo codice
    if (/^(OP|EB)\d+\s*:/i.test(r.set_name ?? '')) return p;
    const n = normName(r.set_name ?? '');
    if (homeNames.get(p)?.has(n)) return p;
    return resolve(r.set_name ?? '') ?? p;
  };
  for (const r of rows) {
    const k = keyOf(r);
    const m = label.get(k) ?? label.set(k, new Map()).get(k)!;
    const nm = r.set_name ?? '';
    m.set(nm, (m.get(nm) ?? 0) + (isBaseId(r.card_image_id ?? '') && prefixOf(r) === k ? 10 : 1));
  }
  const nameOf = (k: string) => {
    const m = label.get(k);
    return m ? [...m.entries()].sort((a, b) => b[1] - a[1])[0][0] : k;
  };
  return { keyOf, nameOf };
}

export function versionLabel(imageId: string, name: string): string {
  const m = imageId.match(/_([a-z]+)(\d+)$/i);
  if (!m) return 'Base';
  const kind = m[1].toLowerCase();
  const n = m[2];
  const tag = name.match(/\(([^)]+)\)\s*$/)?.[1] ?? '';
  if (kind === 'p') return tag && !/^(\d+|Alternate Art|Alt Art|Parallel)/i.test(tag) ? tag : `Parallel ${n}`;
  if (kind === 'r') return `Reprint ${n}`;
  const paren = name.match(/\(([^)]+)\)\s*$/);
  return paren ? paren[1] : `${kind.toUpperCase()} ${n}`;
}
