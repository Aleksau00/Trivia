import { InjectionToken } from '@angular/core';
import type { QuestionBank } from './model';

/** The file format this app version reads (the content tool's `QuestionExporter.FormatVersion`). */
const FORMAT_VERSION = 1;

export type QuestionBankLoader = () => Promise<QuestionBank>;

/** Reads the questions bundled with the app. No network is involved (ADR 0004). */
export async function loadBundledQuestions(): Promise<QuestionBank> {
  const response = await fetch('content/questions.json');
  if (!response.ok) {
    throw new Error(`Couldn't read the questions (${response.status}).`);
  }
  const bank = (await response.json()) as QuestionBank;
  if (bank.version !== FORMAT_VERSION) {
    throw new Error(`Unknown question file version ${bank.version}.`);
  }
  return bank;
}

export const QUESTION_BANK = new InjectionToken<QuestionBankLoader>('QUESTION_BANK', {
  providedIn: 'root',
  factory: () => loadBundledQuestions,
});

/** A question's Serbian text. The options are in the same order as the English ones. */
export interface Translation {
  prompt: string;
  options: string[];
  explanation: string;
}

/** Serbian text by question id (PRD FR-L3). */
export type Translations = Record<string, Translation>;

export async function loadBundledTranslations(): Promise<Translations> {
  const response = await fetch('content/questions.sr.json');
  if (!response.ok) {
    throw new Error(`Couldn't read the translations (${response.status}).`);
  }
  return (await response.json()) as Translations;
}

export const TRANSLATIONS = new InjectionToken<() => Promise<Translations>>('TRANSLATIONS', {
  providedIn: 'root',
  factory: () => loadBundledTranslations,
});
