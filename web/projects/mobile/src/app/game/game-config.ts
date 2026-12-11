import type { Difficulty } from './model';

/** The game's tunables (PRD Appendix B). They change with an app update (ADR 0004). */
export const GAME_CONFIG = {
  daily: {
    /** Difficulty of each Daily Challenge slot, in play order. */
    slots: ['easy', 'easy', 'medium', 'medium', 'hard'] as readonly Difficulty[],
    timerSeconds: 20,
    /** The extended-time option multiplies the timer by this (FR-D5). */
    extendedTimeFactor: 1.5,
  },
  practice: {
    /** Difficulty of each practice slot, in play order. */
    slots: ['easy', 'easy', 'medium', 'medium', 'hard'] as readonly Difficulty[],
    /** The most due mistakes one round brings back. */
    maxReviewItems: 2,
  },
  review: {
    /** Days until a mistake comes back, and again after each time it is then answered right. */
    intervalsDays: [1, 3, 7, 14] as readonly number[],
  },
  xp: {
    practicePerCorrect: 5,
    practicePerfectBonus: 5,
    /** A daily earns its score divided by this, plus the bonus for finishing. */
    dailyScoreDivisor: 10,
    dailyFinishBonus: 10,
    /** Going from level L to L+1 costs this times L. */
    levelStep: 100,
  },
  streak: {
    freezeCap: 2,
    freezeEveryDays: 7,
  },
  mastery: {
    points: { easy: 1, medium: 2, hard: 3 } as Readonly<Record<Difficulty, number>>,
    ranks: [
      { name: 'Novice', from: 0 },
      { name: 'Apprentice', from: 25 },
      { name: 'Adept', from: 75 },
      { name: 'Expert', from: 200 },
      { name: 'Master', from: 500 },
    ],
  },
  stats: {
    /** "Recent" accuracy, score history and the streak calendar cover this many days. */
    recentDays: 30,
  },
  notifications: {
    /** The daily reminder's time until the player picks another, HH:mm. */
    reminderDefault: '19:00',
    /** How many days of reminders are scheduled each time the app is used. */
    daysScheduled: 14,
    /** When a streak worth keeping gets a second nudge (FR-N3). */
    atRiskTime: '21:00',
    atRiskMinStreak: 2,
  },
  scoring: {
    basePoints: { easy: 50, medium: 100, hard: 150 } as Readonly<Record<Difficulty, number>>,
    /** Largest speed bonus, as a share of the base points. */
    speedBonusMax: 0.5,
  },
} as const;

export const TIME_LIMIT_MS = GAME_CONFIG.daily.timerSeconds * 1000;
