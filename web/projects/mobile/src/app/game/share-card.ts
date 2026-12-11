import type { DailyResult } from './game.service';

/** The spoiler-free card for a day's result (PRD FR-SH1): no question text or answers. */
export function shareCard(result: DailyResult): string {
  const date = new Date(`${result.date}T00:00:00`).toLocaleDateString('en-GB', {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
  });
  const seconds = Math.round(result.totalElapsedMs / 1000);
  const lines = [
    `Daily Trivia · ${date.replace(',', '')}`,
    `${result.score} pts · ${result.correctCount}/${result.questionCount} · ${seconds}s`,
    result.slots.map((s) => (s.isCorrect ? '🟩' : '🟥')).join(''),
    result.slots.map((s) => s.difficulty.charAt(0).toUpperCase()).join('  '),
  ];
  if (result.streak > 1) {
    lines.push(`🔥 ${result.streak}-day streak`);
  }
  return lines.join('\n');
}
