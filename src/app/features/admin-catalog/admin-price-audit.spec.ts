import { matching } from './admin-price-audit';

describe('rapporto prezzi', () => {
  const lines = ['OP02-004 [p] 1 versioni senza abbinamento', 'OP09-118_p2: prezzo sospetto'];
  it('senza testo mostra tutto', () => expect(matching(lines, ' ')).toEqual(lines));
  it('filtra per codice senza maiuscole', () => expect(matching(lines, 'op09')).toEqual([lines[1]]));
  it('gestisce un elenco mancante', () => expect(matching(undefined, 'x')).toEqual([]));
});
