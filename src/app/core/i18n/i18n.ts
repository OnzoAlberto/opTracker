import { Injectable, computed, signal } from '@angular/core';
import { DE } from './de';
import { EN } from './en';
import { ES } from './es';
import { FR } from './fr';

export type Lang = 'en' | 'it' | 'fr' | 'de' | 'es';

export const LANGUAGES: { code: Lang; label: string; locale: string }[] = [
  { code: 'en', label: 'English', locale: 'en-GB' },
  { code: 'it', label: 'Italiano', locale: 'it-IT' },
  { code: 'fr', label: 'Français', locale: 'fr-FR' },
  { code: 'de', label: 'Deutsch', locale: 'de-DE' },
  { code: 'es', label: 'Español', locale: 'es-ES' },
];

const STORAGE_KEY = 'optcg.lang';

/**
 * Traduzioni: la chiave è il testo italiano (che è anche la lingua "di partenza"),
 * ogni dizionario mappa chiave → testo tradotto. Parametri con {nome}; un testo
 * "singolare|plurale" sceglie la forma in base al parametro n.
 */
const DICTS: Partial<Record<Lang, Record<string, string>>> = { en: EN, fr: FR, de: DE, es: ES };

@Injectable({ providedIn: 'root' })
export class I18n {
  readonly lang = signal<Lang>(this.initial());
  readonly locale = computed(() => LANGUAGES.find((l) => l.code === this.lang())!.locale);

  setLang(l: Lang) {
    this.lang.set(l);
    try {
      localStorage.setItem(STORAGE_KEY, l);
    } catch {
      /* storage non disponibile */
    }
    document.documentElement.lang = l;
  }

  /** traduce `key` nella lingua corrente (legge il segnale: i template si aggiornano da soli) */
  t(key: string, params?: Record<string, string | number | undefined | null>): string {
    let s = DICTS[this.lang()]?.[key] ?? key;
    if (s.includes('|') && params?.['n'] !== undefined) {
      const [one, many] = s.split('|');
      s = Number(params['n']) === 1 ? one : many;
    }
    if (params) s = s.replace(/\{(\w+)\}/g, (m, k: string) => (params[k] == null ? m : String(params[k])));
    return s;
  }

  private initial(): Lang {
    try {
      const v = localStorage.getItem(STORAGE_KEY);
      if (LANGUAGES.some((l) => l.code === v)) {
        document.documentElement.lang = v!;
        return v as Lang;
      }
    } catch {
      /* ignora */
    }
    return 'en';
  }
}
