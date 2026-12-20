import { openingStats } from './openings';
import { Opening } from './models';

const op = (set: string, packs: number, spent: number): Opening => ({ id: set + packs, date: '2026-12-20', set, packs, spent, note: '' });

describe('openingStats', () => {
  it('registro vuoto', () => {
    expect(openingStats([])).toMatchObject({ entries: 0, packs: 0, spent: 0, perPack: 0, bySet: [] });
  });

  it('somma buste e spesa e ordina i set per buste', () => {
    const s = openingStats([op('OP-01', 6, 30), op('OP-09', 24, 96), op('OP-01', 4, 20)]);
    expect(s).toMatchObject({ entries: 3, packs: 34, spent: 146 });
    expect(s.bySet.map((x) => x.set)).toEqual(['OP-09', 'OP-01']);
    expect(s.bySet[1]).toMatchObject({ packs: 10, spent: 50 });
  });

  it('la media per busta ignora le aperture senza spesa', () => {
    expect(openingStats([op('OP-01', 10, 0), op('OP-02', 4, 20)]).perPack).toBe(5);
  });
});
