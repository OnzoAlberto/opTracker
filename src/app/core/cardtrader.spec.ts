import { cardTraderUrl, withShareCode } from './cardtrader';

describe('cardtrader', () => {
  it('aggiunge il codice con ? o con & se ci sono già parametri', () => {
    expect(withShareCode('https://www.cardtrader.com/it-IT/magic', 'abc')).toBe('https://www.cardtrader.com/it-IT/magic?share_code=abc');
    expect(withShareCode('https://www.cardtrader.com/it-IT/p?foo=bar', 'abc')).toBe('https://www.cardtrader.com/it-IT/p?foo=bar&share_code=abc');
  });
  it('porta alla pagina della carta se il blueprint è noto', () => {
    expect(cardTraderUrl(74073, 'abc')).toBe('https://www.cardtrader.com/it-IT/cards/74073?share_code=abc');
  });
  it('altrimenti porta alla pagina di One Piece', () => {
    expect(cardTraderUrl(undefined, 'abc')).toBe('https://www.cardtrader.com/it-IT/one-piece?share_code=abc');
  });
  it('usa il codice del sito di default', () => {
    expect(cardTraderUrl(1)).toContain('share_code=alberto_obj');
  });
});
