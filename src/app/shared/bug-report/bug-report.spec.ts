import { describe, expect, it } from 'vitest';
import { SITE } from '../../core/site';
import { reportBody, reportLink } from './bug-report';

const ctx = { page: '/top?set=OP13', lang: 'it', browser: 'TestBrowser' };

describe('segnalazione bug', () => {
  it('aggiunge solo pagina, lingua e browser', () => {
    const body = reportBody('  Il grafico non si vede  ', ctx);

    expect(body.startsWith('Il grafico non si vede\n')).toBe(true);
    expect(body).toContain('Page: /top?set=OP13');
    expect(body).toContain('Language: it');
    expect(body).toContain('Browser: TestBrowser');
  });

  it('taglia i messaggi troppo lunghi', () => {
    expect(reportBody('x'.repeat(5000), ctx).split('\n\n---')[0].length).toBe(1500);
  });

  it("prepara un link mailto all'indirizzo di contatto con oggetto e testo codificati", () => {
    const link = reportLink('bug', 'ciao & grazie');

    expect(link.startsWith(`mailto:${SITE.contactEmail}?subject=`)).toBe(true);
    expect(link).toContain(encodeURIComponent('[Bug] ' + SITE.name));
    expect(link).toContain('body=ciao%20%26%20grazie');
    expect(reportLink('idea', 'x')).toContain(encodeURIComponent('[Idea]'));
  });
});
