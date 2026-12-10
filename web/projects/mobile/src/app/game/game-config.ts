import type { Difficulty } from './model';

/** The game's tunables (PRD Appendix B). They change with an app update (ADR 0004). */
export const GAME_CONFIG = {
  daily: {
    /** Difficulty of each Daily Challenge slot, in play order. */
    slots: ['easy', 'easy', 'medium', 'medium', 'hard'] as readonly Difficulty[],
    timerSeconds: 20,
  },
  scoring: {
    basePoints: { easy: 50, medium: 100, hard: 150 } as Readonly<Record<Difficulty, number>>,
    /** Largest speed bonus, as a share of the base points. */
    speedBonusMax: 0.5,
  },
} as const;

export const TIME_LIMIT_MS = GAME_CONFIG.daily.timerSeconds * 1000;
