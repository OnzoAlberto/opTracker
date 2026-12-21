import { ADS_SRC, Ads, adsEnabled, loadAdSense } from './ads';

const SITE_URL = 'https://example.onrender.com';
const CLIENT = 'ca-pub-1234567890123456';

describe('adsEnabled', () => {
  it('spenta senza ID o con ID non validi', () => {
    expect(adsEnabled('example.onrender.com', '', '', SITE_URL)).toBe(false);
    expect(adsEnabled('example.onrender.com', CLIENT, '', SITE_URL)).toBe(false);
    expect(adsEnabled('example.onrender.com', 'ca-pub-x"><script>', '123456789', SITE_URL)).toBe(false);
  });
  it('spenta in locale o su altri indirizzi', () => {
    expect(adsEnabled('localhost', CLIENT, '1234567890', SITE_URL)).toBe(false);
  });
  it('accesa con ID validi sull\'indirizzo pubblico', () => {
    expect(adsEnabled('example.onrender.com', CLIENT, '1234567890', SITE_URL)).toBe(true);
  });
});

describe('loadAdSense', () => {
  afterEach(() => document.head.querySelectorAll(`script[src^="${ADS_SRC}"]`).forEach((s) => s.remove()));

  it('aggiunge lo script una volta sola', () => {
    expect(loadAdSense(document, CLIENT)).toBe(true);
    expect(loadAdSense(document, CLIENT)).toBe(false);
    expect(document.querySelectorAll(`script[src^="${ADS_SRC}"]`).length).toBe(1);
  });
});

describe('Ads consent', () => {
  beforeEach(() => localStorage.removeItem('ads-consent'));

  it('parte senza scelta e la ricorda', () => {
    const a = new Ads();
    expect(a.consent()).toBeNull();
    a.accept();
    expect(a.consent()).toBe('yes');
    expect(new Ads().consent()).toBe('yes');
    a.decline();
    expect(new Ads().consent()).toBe('no');
    a.reset();
    expect(new Ads().consent()).toBeNull();
  });
});
