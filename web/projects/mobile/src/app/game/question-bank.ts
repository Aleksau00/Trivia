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
