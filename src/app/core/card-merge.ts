import { Card, CardSet } from './models';

const natural = (a: string, b: string) => a.localeCompare(b, 'en', { numeric: true });

/**
 * Una carta può comparire in più espansioni (la base in OP09, una versione alternativa in un Premium Booster...):
 * la modale deve mostrarle tutte, non solo quelle del primo set in cui si trova il codice.
 */
export function mergeCard(sets: readonly Pick<CardSet, 'cards'>[], code: string): Card | null {
  const target = code.toUpperCase();
  let out: Card | null = null;
  for (const s of sets) {
    const c = s.cards.find((x) => x.code.toUpperCase() === target);
    if (!c) continue;
    if (!out) out = { ...c, versions: [...c.versions] };
    else for (const v of c.versions) if (!out.versions.some((x) => x.imageId === v.imageId)) out.versions.push(v);
  }
  out?.versions.sort((a, b) => natural(a.imageId, b.imageId));
  return out;
}
