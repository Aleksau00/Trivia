import type { Progress, Question } from './model';
import type { Translations } from './question-bank';

/**
 * The questions to draw from in Serbian (PRD FR-L4): every translated one, plus English ones only for a
 * topic and difficulty where no translated question is left unseen, so the game never starts repeating
 * itself while the translation is incomplete.
 */
export function serbianPool(
  questions: readonly Question[],
  translations: Translations,
  seen: Progress['seen'],
): Question[] {
  const cell = (q: Question) => `${q.topicId}-${q.difficulty}`;
  const translated: Question[] = [];
  const unseen = new Set<string>();
  for (const question of questions) {
    const text = translations[question.id];
    if (text && text.options.length === question.options.length) {
      translated.push({ ...question, ...text });
      if (seen[question.id] === undefined) {
        unseen.add(cell(question));
      }
    }
  }
  const fallback = questions.filter((q) => !translations[q.id] && !unseen.has(cell(q)));
  // Seen translated questions stay in the list, for mistake review.
  return [...translated, ...fallback];
}
