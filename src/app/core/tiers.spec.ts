import { TopRow } from './models';
import { MIN_PLAYERS, SPICY, TIERS, mergeRows, rateTiers, tierOf } from './tiers';

const row = (code: string, players: number, topCut: number): TopRow => ({
  code,
  colors: ['Red'],
  players,
  events: 5,
  wins: 0,
  topCut,
  last: '2026-12-01',
  share: 0,
  topCutShare: 0,
  conversion: 0,
});

describe('rateTiers', () => {
  it('ignora le voci che non sono leader (es. "Other") e non le conta nelle quote', () => {
    const r = rateTiers([row('OP01-001', 100, 20), row('Other', 900, 0)]);
    expect(r.map((e) => e.row.code)).toEqual(['OP01-001']);
    expect(r[0].share).toBeCloseTo(100);
  });

  it('senza giocatori o senza top cut non ci sono tier', () => {
    expect(rateTiers([])).toEqual([]);
    expect(rateTiers([row('OP01-001', 50, 0)])).toEqual([]);
  });

  it('un leader più forte della media e molto giocato sta sopra uno debole e poco giocato', () => {
    const r = rateTiers([row('OP01-001', 300, 90), row('OP02-001', 300, 20), row('OP03-001', 40, 4)]);
    expect(r.map((e) => e.row.code)).toEqual(['OP01-001', 'OP02-001', 'OP03-001']);
    expect(r[0].perf).toBeGreaterThan(1);
    expect(r[1].perf).toBeLessThan(1);
  });

  it('con pochi giocatori la conversione si avvicina alla media (correzione bayesiana)', () => {
    const base = [row('OP01-001', 500, 100)];
    const few = rateTiers([...base, row('OP02-001', 5, 5)]).find((e) => e.row.code === 'OP02-001')!;
    const many = rateTiers([...base, row('OP03-001', 100, 100)]).find((e) => e.row.code === 'OP03-001')!;
    expect(few.perf).toBeLessThan(many.perf);
  });

  it(`sotto ${MIN_PLAYERS} giocatori il leader resta senza tier`, () => {
    const r = rateTiers([row('OP01-001', 300, 60), row('OP02-001', MIN_PLAYERS - 1, 10), row('OP03-001', MIN_PLAYERS, 5)]);
    expect(r.find((e) => e.row.code === 'OP02-001')!.tier).toBeNull();
    expect(r.find((e) => e.row.code === 'OP03-001')!.tier).not.toBeNull();
  });

  it('un top cut più grande dei giocatori (dati incoerenti) vale come se fossero tutti arrivati al top cut', () => {
    const weird = rateTiers([row('OP01-001', 300, 60), row('OP02-001', 25, 99)]).find((e) => e.row.code === 'OP02-001')!;
    const capped = rateTiers([row('OP01-001', 300, 60), row('OP02-001', 25, 25)]).find((e) => e.row.code === 'OP02-001')!;
    expect(weird.perf).toBeCloseTo(capped.perf);
  });

  it('i punteggi stanno tra 0 e 100 e sono in ordine decrescente', () => {
    const r = rateTiers([row('OP01-001', 800, 400), row('OP02-001', 100, 5), row('OP03-001', 60, 30)]);
    r.forEach((e) => {
      expect(e.score).toBeGreaterThanOrEqual(0);
      expect(e.score).toBeLessThanOrEqual(100);
    });
    expect(r.map((e) => e.score)).toEqual([...r.map((e) => e.score)].sort((a, b) => b - a));
  });
});

describe('tier spicy', () => {
  // media del campo: 3 leader grandi con conversione 20% (top cut/giocatori)
  const field = [row('OP01-001', 400, 80), row('OP02-001', 300, 60), row('OP03-001', 300, 60)];
  const tierFor = (r: TopRow) => rateTiers([...field, r]).find((e) => e.row.code === r.code)!.tier;

  it('un leader di nicchia con buoni risultati è spicy', () => {
    expect(tierFor(row('OP09-001', 20, 5))).toBe('spicy');
  });

  it('vale anche per chi ha pochi dati (da 10 giocatori), ma non sotto', () => {
    expect(tierFor(row('OP09-001', SPICY.minPlayers, 4))).toBe('spicy');
    expect(tierFor(row('OP09-001', SPICY.minPlayers - 1, 4))).toBeNull();
  });

  it('servono almeno due top cut: un colpo di fortuna non basta', () => {
    expect(tierFor(row('OP09-001', 10, SPICY.minCut - 1))).toBeNull();
  });

  it('la conversione deve essere sopra la media, non uguale o sotto', () => {
    expect(tierFor(row('OP09-001', 20, 4))).toBe('C');
    expect(tierFor(row('OP09-001', 20, 3))).toBe('C');
  });

  it('non è spicy chi ha una quota alta', () => {
    const big = rateTiers([row('OP01-001', 1000, 100), row('OP09-001', 100, 15)]).find((e) => e.row.code === 'OP09-001')!;
    expect(big.share).toBeGreaterThan(SPICY.maxShare);
    expect(big.tier).not.toBe('spicy');
  });

  it('chi ha già un tier S, A o B lo mantiene', () => {
    const r = rateTiers([...field, row('OP09-001', 25, 20)]).find((e) => e.row.code === 'OP09-001')!;
    expect(['S', 'A', 'B']).toContain(r.tier);
  });
});

describe('mergeRows', () => {
  it('unisce lo stesso leader scritto con uno spazio in fondo', () => {
    const merged = mergeRows([row('OP17-039', 100, 20), row('OP17-039 ', 50, 0), row('OP01-001', 10, 1)]);
    expect(merged.length).toBe(2);
    const m = merged.find((r) => r.code === 'OP17-039')!;
    expect(m.players).toBe(150);
    expect(m.topCut).toBe(20);
  });

  it('rateTiers non mostra il doppione', () => {
    const e = rateTiers([row('OP17-039', 100, 20), row('OP17-039 ', 50, 0), row('OP01-001', 100, 10)]);
    expect(e.filter((x) => x.row.code === 'OP17-039').length).toBe(1);
  });
});

describe('tierOf', () => {
  it.each([
    [100, 'S'],
    [75, 'S'],
    [74.9, 'A'],
    [58, 'A'],
    [57.9, 'B'],
    [40, 'B'],
    [39.9, 'C'],
    [0, 'C'],
  ])('%d → %s', (score, tier) => {
    expect(tierOf(score)).toBe(tier);
  });

  it('i tier sono cinque, dal migliore, con gli spicy in fondo', () => {
    expect(TIERS).toEqual(['S', 'A', 'B', 'C', 'spicy']);
  });
});
