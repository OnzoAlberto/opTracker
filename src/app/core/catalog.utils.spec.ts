import { RawCard } from './models';
import { natural, parseColors, prefixRank, rarityRank, releaseKeyer, versionLabel } from './catalog.utils';

const card = (id: string, set: string, name = 'Zoro'): RawCard =>
  ({ card_set_id: id.split('_')[0], card_image_id: id, set_name: set, card_name: name }) as RawCard;

describe('catalog.utils', () => {
  describe('rarityRank', () => {
    it('ordina le rarità dalla più comune alla più rara', () => {
      const sorted = ['SEC', 'C', 'SR', 'L', 'R', 'UC'].sort((a, b) => rarityRank(a) - rarityRank(b));
      expect(sorted).toEqual(['L', 'C', 'UC', 'R', 'SR', 'SEC']);
    });

    it('ignora maiuscole/minuscole e mette le sconosciute in fondo', () => {
      expect(rarityRank('sr')).toBe(rarityRank('SR'));
      expect(rarityRank('???')).toBe(99);
    });
  });

  describe('natural', () => {
    it('ordina i numeri nei codici in modo naturale', () => {
      expect(['OP01-010', 'OP01-002', 'OP01-001'].sort(natural)).toEqual(['OP01-001', 'OP01-002', 'OP01-010']);
      expect(['OP10', 'OP2', 'OP1'].sort(natural)).toEqual(['OP1', 'OP2', 'OP10']);
    });
  });

  describe('prefixRank', () => {
    it('ordina OP, EB, PRB, ST, P e mette gli altri in fondo', () => {
      const keys = ['P', 'ST01', 'XX1', 'PRB01', 'EB01', 'OP12'];
      expect(keys.sort((a, b) => prefixRank(a) - prefixRank(b))).toEqual(['OP12', 'EB01', 'PRB01', 'ST01', 'P', 'XX1']);
    });
  });

  describe('versionLabel', () => {
    it('riconosce la versione base', () => {
      expect(versionLabel('OP01-001', 'Zoro')).toBe('Base');
    });

    it('numera le parallel senza nome tra parentesi', () => {
      expect(versionLabel('OP01-001_p1', 'Zoro (Parallel)')).toBe('Parallel 1');
      expect(versionLabel('OP01-001_p2', 'Zoro')).toBe('Parallel 2');
    });

    it('usa il nome tra parentesi per le promo speciali', () => {
      expect(versionLabel('OP01-001_p3', 'Zoro (Treasure Cup)')).toBe('Treasure Cup');
    });

    it('riconosce le ristampe', () => {
      expect(versionLabel('OP01-001_r1', 'Zoro')).toBe('Reprint 1');
    });

    it('per gli altri tipi usa il testo tra parentesi o il codice', () => {
      expect(versionLabel('OP01-001_s1', 'Zoro (Super Parallel)')).toBe('Super Parallel');
      expect(versionLabel('OP01-001_s1', 'Zoro')).toBe('S 1');
    });
  });

  describe('releaseKeyer', () => {
    it('lascia le carte base nel set del loro codice', () => {
      const { keyOf, nameOf } = releaseKeyer([card('OP01-001', 'Romance Dawn'), card('OP01-002', 'Romance Dawn')]);
      expect(keyOf(card('OP01-001', 'Romance Dawn'))).toBe('OP01');
      expect(nameOf('OP01')).toBe('Romance Dawn');
    });

    it('assegna le alt art al set di uscita indicato dal nome', () => {
      const rows = [card('OP01-001', 'Romance Dawn'), card('OP01-001_p1', 'Premium Booster -The Best-')];
      const { keyOf } = releaseKeyer(rows);
      expect(keyOf(rows[1])).toBe('PRB01');
    });

    it('tiene nel set del codice una ristampa etichettata \"OP18: Nome\"', () => {
      const rows = [card('OP11-009', 'A Fist of Divine Speed'), card('OP11-009_r1', 'OP18: The Dominance of God'), card('OP18-001', 'The Dominance of God')];
      const { keyOf } = releaseKeyer(rows);
      expect(keyOf(rows[1])).toBe('OP11');
      expect(keyOf(rows[2])).toBe('OP18');
    });

    it('riconosce promo e starter deck', () => {
      const rows = [card('OP01-001', 'Romance Dawn'), card('OP01-001_p1', 'Promotion Pack'), card('OP01-001_p2', 'Starter Deck 3')];
      const { keyOf } = releaseKeyer(rows);
      expect(keyOf(rows[1])).toBe('P');
      expect(keyOf(rows[2])).toBe('ST03');
    });
  });
});

describe('parseColors', () => {
  it.each([
    ['Red', ['red']],
    ['Green Red', ['green', 'red']],
    ['Red/Green', ['red', 'green']],
    ['blue,  purple', ['blue', 'purple']],
    ['Red Red', ['red']],
    ['', []],
    ['Character', []],
    ['Red Character', ['red']],
  ])('%j → %j', (input, out) => {
    expect(parseColors(input)).toEqual(out);
  });

  it('null e undefined non hanno colori', () => {
    expect(parseColors(null)).toEqual([]);
    expect(parseColors(undefined)).toEqual([]);
  });
});
