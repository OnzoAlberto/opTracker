import { DE } from './de';
import { EN } from './en';
import { ES } from './es';
import { FR } from './fr';
import { I18n, LANGUAGES } from './i18n';

const placeholders = (s: string) => [...s.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();

describe('I18n', () => {
  beforeEach(() => localStorage.clear());

  it('la lingua predefinita è l’inglese', () => {
    expect(new I18n().lang()).toBe('en');
  });

  it('ripristina la lingua salvata e aggiorna <html lang>', () => {
    localStorage.setItem('optcg.lang', 'de');
    const i18n = new I18n();
    expect(i18n.lang()).toBe('de');
    expect(document.documentElement.lang).toBe('de');
  });

  it('ignora una lingua salvata non supportata', () => {
    localStorage.setItem('optcg.lang', 'xx');
    expect(new I18n().lang()).toBe('en');
  });

  it('setLang salva la scelta e cambia il locale', () => {
    const i18n = new I18n();
    i18n.setLang('it');
    expect(localStorage.getItem('optcg.lang')).toBe('it');
    expect(i18n.locale()).toBe('it-IT');
  });

  it('in italiano restituisce la chiave così com’è', () => {
    const i18n = new I18n();
    i18n.setLang('it');
    expect(i18n.t('Collezione')).toBe('Collezione');
  });

  it('traduce nelle altre lingue e ricade sulla chiave se manca', () => {
    const i18n = new I18n();
    const key = Object.keys(EN)[0];
    expect(i18n.t(key)).toBe(EN[key]);
    expect(i18n.t('chiave inesistente')).toBe('chiave inesistente');
  });

  it('sostituisce i parametri {nome}', () => {
    const i18n = new I18n();
    i18n.setLang('it');
    expect(i18n.t('Ciao {name}, {n} carte', { name: 'Zoro', n: 3 })).toBe('Ciao Zoro, 3 carte');
  });

  it('lascia intatto un segnaposto senza valore', () => {
    const i18n = new I18n();
    i18n.setLang('it');
    expect(i18n.t('Ciao {name}', { name: null })).toBe('Ciao {name}');
  });

  it('sceglie singolare o plurale con il parametro n', () => {
    const i18n = new I18n();
    i18n.setLang('it');
    expect(i18n.t('{n} carta|{n} carte', { n: 1 })).toBe('1 carta');
    expect(i18n.t('{n} carta|{n} carte', { n: 0 })).toBe('0 carte');
    expect(i18n.t('{n} carta|{n} carte', { n: 5 })).toBe('5 carte');
  });

  it('le lingue elencate sono en, it, fr, de, es', () => {
    expect(LANGUAGES.map((l) => l.code)).toEqual(['en', 'it', 'fr', 'de', 'es']);
  });
});

describe('dizionari', () => {
  const dicts = { fr: FR, de: DE, es: ES };

  for (const [name, dict] of Object.entries(dicts)) {
    it(`${name} ha le stesse chiavi dell’inglese`, () => {
      expect(Object.keys(dict).sort()).toEqual(Object.keys(EN).sort());
    });
  }

  for (const [name, dict] of Object.entries({ en: EN, ...dicts })) {
    it(`${name}: nessuna traduzione vuota`, () => {
      for (const [k, v] of Object.entries(dict)) expect(v.trim(), k).not.toBe('');
    });

    it(`${name}: segnaposto e forme singolare|plurale coerenti con la chiave`, () => {
      for (const [k, v] of Object.entries(dict)) {
        expect(placeholders(v), k).toEqual(placeholders(k));
        expect(v.includes('|'), k).toBe(k.includes('|'));
      }
    });
  }
});
