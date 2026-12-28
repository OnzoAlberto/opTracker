import { growthEur, growthPct } from './growth';

describe('crescita del prezzo', () => {
  it('una carta da 20 a 50 cresce più di una ferma a 50', () => {
    expect(growthPct(50, 20, false)).toBe(150);
    expect(growthPct(50, undefined, false)).toBe(0);
  });
  it('ignora stime e riferimenti non validi', () => {
    expect(growthPct(50, 20, true)).toBe(0);
    expect(growthPct(50, 0, false)).toBe(0);
    expect(growthPct(0, 20, false)).toBe(0);
  });
  it('in valuta: 20 → 50 sono +30 per copia, senza riferimento 0', () => {
    expect(growthEur(50, 20, false)).toBe(30);
    expect(growthEur(50, undefined, false)).toBe(0);
    expect(growthEur(50, 20, true)).toBe(0);
  });
  it('mostra anche i cali', () => {
    expect(growthPct(10, 20, false)).toBe(-50);
  });
});
