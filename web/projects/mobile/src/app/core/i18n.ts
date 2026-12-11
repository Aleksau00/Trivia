import { signal } from '@angular/core';
import { SERBIAN } from './serbian';

export type Language = 'en' | 'sr';

/** The language on screen. GameService sets it from the saved setting (PRD FR-L1). */
export const language = signal<Language>('en');

/** The phone's language, used until the player picks one. */
export function phoneLanguage(): Language {
  return globalThis.navigator?.language?.toLowerCase().startsWith('sr') ? 'sr' : 'en';
}

/**
 * App text in the current language (FR-L2). The English text is the key, so a missing translation shows
 * English. `{name}` is replaced by `values.name`. Reading the signal makes templates update on a switch.
 */
export function tr(text: string, values: Record<string, string | number> = {}): string {
  const translated = language() === 'sr' ? (SERBIAN[text] ?? text) : text;
  return translated.replace(/\{(\w+)\}/g, (match, name: string) => String(values[name] ?? match));
}

const PLURALS = {
  freeze: { en: ['freeze', 'freezes'], sr: ['zamrzavanje', 'zamrzavanja', 'zamrzavanja'] },
  mistake: {
    en: ['mistake due for review', 'mistakes due for review'],
    sr: ['greška za ponavljanje', 'greške za ponavljanje', 'grešaka za ponavljanje'],
  },
} as const;

/** "1 freeze", "2 freezes"; Serbian has a third form (1 greška, 2 greške, 5 grešaka). */
export function plural(n: number, word: keyof typeof PLURALS): string {
  if (language() === 'en') {
    return `${n} ${PLURALS[word].en[n === 1 ? 0 : 1]}`;
  }
  const form =
    n % 10 === 1 && n % 100 !== 11
      ? 0
      : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14)
        ? 1
        : 2;
  return `${n} ${PLURALS[word].sr[form]}`;
}

/** The locale for dates. */
export function dateLocale(): string {
  return language() === 'sr' ? 'sr-Latn-RS' : 'en-GB';
}
