import { BANNED, BANNED_PAIRS, RESTRICTED, UNLIMITED, copyLimit } from './rules';

describe('rules', () => {
  it('il limite normale è 4 copie', () => {
    expect(copyLimit('OP01-001')).toBe(4);
  });

  it('le carte senza limite non hanno tetto', () => {
    for (const code of UNLIMITED) expect(copyLimit(code)).toBe(Infinity);
  });

  it('le carte con limite ridotto usano il valore indicato', () => {
    for (const [code, n] of Object.entries(RESTRICTED)) expect(copyLimit(code)).toBe(n);
  });

  it('i codici delle liste sono nel formato XX00-000', () => {
    const re = /^[A-Z]+\d+-\d{3}$/;
    for (const code of [...Object.keys(BANNED), ...BANNED_PAIRS.flat(), ...UNLIMITED, ...Object.keys(RESTRICTED)]) {
      expect(code).toMatch(re);
    }
  });

  it('ogni coppia vietata è formata da due carte diverse', () => {
    for (const [a, b] of BANNED_PAIRS) expect(a).not.toBe(b);
  });
});
