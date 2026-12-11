import { dateLocale, tr } from '../core/i18n';
import type { DailyResult } from './game.service';

/** The spoiler-free card for a day's result (PRD FR-SH1): no question text or answers. */
export function shareCard(result: DailyResult): string {
  const date = new Date(`${result.date}T00:00:00`).toLocaleDateString(dateLocale(), {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
  });
  const seconds = Math.round(result.totalElapsedMs / 1000);
  const lines = [
    `Kvizu · ${date.replace(',', '')}`,
    tr('{score} pts · {correct}/{total} · {seconds}s', {
      score: result.score,
      correct: result.correctCount,
      total: result.questionCount,
      seconds,
    }),
    result.slots.map((s) => (s.isCorrect ? '🟩' : '🟥')).join(''),
    result.slots
      .map((s) => tr(s.difficulty.charAt(0).toUpperCase() + s.difficulty.slice(1))[0])
      .join('  '),
  ];
  if (result.streak > 1) {
    lines.push(tr('🔥 {n}-day streak', { n: result.streak }));
  }
  return lines.join('\n');
}
