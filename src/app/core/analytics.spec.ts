import { BEACON_SRC, loadAnalytics } from './analytics';

const SITE_URL = 'https://example.onrender.com';

describe('loadAnalytics', () => {
  afterEach(() => document.head.querySelectorAll(`script[src="${BEACON_SRC}"]`).forEach((s) => s.remove()));

  it('non fa nulla senza token', () => {
    expect(loadAnalytics(document, 'example.onrender.com', '', SITE_URL)).toBe(false);
    expect(document.querySelector(`script[src="${BEACON_SRC}"]`)).toBeNull();
  });

  it('non parte in locale o su altri indirizzi', () => {
    expect(loadAnalytics(document, 'localhost', 'abc', SITE_URL)).toBe(false);
    expect(document.querySelector(`script[src="${BEACON_SRC}"]`)).toBeNull();
  });

  it('aggiunge lo script con il token sull\'indirizzo pubblico', () => {
    expect(loadAnalytics(document, 'example.onrender.com', 'abc', SITE_URL)).toBe(true);
    const s = document.querySelector(`script[src="${BEACON_SRC}"]`)!;
    expect(JSON.parse(s.getAttribute('data-cf-beacon')!)).toEqual({ token: 'abc' });
  });

  it('non aggiunge lo script due volte', () => {
    loadAnalytics(document, 'example.onrender.com', 'abc', SITE_URL);
    expect(loadAnalytics(document, 'example.onrender.com', 'abc', SITE_URL)).toBe(false);
    expect(document.querySelectorAll(`script[src="${BEACON_SRC}"]`).length).toBe(1);
  });
});
