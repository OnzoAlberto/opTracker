import { extractCodes, firstKnown, normalizeCode } from './scan';

describe('scan', () => {
  it('trova i codici nel testo dell\'OCR', () => {
    expect(extractCodes('Nico Robin\nOP11-009 C 3')).toEqual(['OP11-009']);
    expect(extractCodes('ST10-003  e  EB01-012')).toEqual(['ST10-003', 'EB01-012']);
    expect(extractCodes('PRB01-001 / P-045')).toEqual(['PRB01-001', 'P-045']);
  });

  it('corregge le confusioni tipiche dell\'OCR', () => {
    expect(extractCodes('OP1l-OO9')).toEqual(['OP11-009']);
    expect(extractCodes('0P01-001')).toEqual([]);
  });

  it('ignora il testo che non è un codice e i doppioni', () => {
    expect(extractCodes('Straw Hat Crew 4000 DON!!x2')).toEqual([]);
    expect(extractCodes('OP01-001 OP01-001')).toEqual(['OP01-001']);
    expect(extractCodes('OP1-001')).toEqual([]);
  });

  it('sceglie il primo codice presente nel catalogo', () => {
    expect(firstKnown(['XX-1', 'OP01-001'], new Set(['OP01-001']))).toBe('OP01-001');
    expect(firstKnown(['OP09-999'], new Set(['OP01-001']))).toBeNull();
  });

  it('normalizza i codici scritti a mano', () => {
    expect(normalizeCode('op01001')).toBe('OP01-001');
    expect(normalizeCode(' st 10 - 003 ')).toBe('ST10-003');
    expect(normalizeCode('p045')).toBe('P-045');
    expect(normalizeCode('boh')).toBe('BOH');
  });
});
