import { Opening } from './models';

export interface OpeningStats {
  entries: number;
  packs: number;
  spent: number;
  /** spesa media per busta (0 se non c'è spesa registrata) */
  perPack: number;
  bySet: { set: string; packs: number; spent: number }[];
}

/** totali e ripartizione per set di un registro di aperture */
export function openingStats(list: Opening[]): OpeningStats {
  const by = new Map<string, { packs: number; spent: number }>();
  let packs = 0;
  let spent = 0;
  let paidPacks = 0;
  for (const o of list) {
    packs += o.packs;
    spent += o.spent;
    if (o.spent > 0) paidPacks += o.packs;
    const b = by.get(o.set) ?? { packs: 0, spent: 0 };
    b.packs += o.packs;
    b.spent += o.spent;
    by.set(o.set, b);
  }
  return {
    entries: list.length,
    packs,
    spent,
    perPack: paidPacks ? spent / paidPacks : 0,
    bySet: [...by].map(([set, v]) => ({ set, ...v })).sort((a, b) => b.packs - a.packs),
  };
}
