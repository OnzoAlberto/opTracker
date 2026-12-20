import { describe, expect, it } from 'vitest';
import { reportPayload } from './bug-report';

const ctx = { page: '/top?set=OP13', lang: 'it', browser: 'TestBrowser' };

describe('segnalazione bug', () => {
  it('invia descrizione, contatto facoltativo e solo pagina, lingua e browser', () => {
    expect(reportPayload('bug', '  Il grafico non si vede  ', ' a@b.it ', ctx)).toEqual({
      kind: 'bug', message: 'Il grafico non si vede', contact: 'a@b.it', page: '/top?set=OP13', lang: 'it', browser: 'TestBrowser',
    });
  });

  it('taglia i testi troppo lunghi', () => {
    const p = reportPayload('idea', 'x'.repeat(5000), 'y'.repeat(500), { page: 'p'.repeat(500), lang: 'l'.repeat(50), browser: 'b'.repeat(500) });

    expect(p.message.length).toBe(2000);
    expect(p.contact.length).toBe(200);
    expect(p.page.length).toBe(300);
    expect(p.lang.length).toBe(16);
    expect(p.browser.length).toBe(300);
  });
});
