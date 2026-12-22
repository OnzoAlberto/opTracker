import { colorValue, toggleColor } from './admin-promo-colors';

describe('colori promo', () => {
  it('aggiunge e toglie un colore', () => {
    expect(toggleColor([], 'Red')).toEqual(['Red']);
    expect(toggleColor(['Red'], 'Red')).toEqual([]);
  });
  it('tiene al massimo due colori: esce il più vecchio', () => {
    expect(toggleColor(['Red', 'Green'], 'Blue')).toEqual(['Green', 'Blue']);
  });
  it('compone il valore come nel catalogo', () => {
    expect(colorValue(['Red', 'Green'])).toBe('Red/Green');
    expect(colorValue(['Black'])).toBe('Black');
  });
});
