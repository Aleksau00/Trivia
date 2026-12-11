import { GAME_CONFIG, TIME_LIMIT_MS } from './game-config';
import type { Attempt, Difficulty, Progress, Question, Slot } from './model';

/** Returns a number in [0, 1), like Math.random. Tests pass their own. */
export type Random = () => number;

/** The phone's calendar date as yyyy-MM-dd, which is what a "day" means (PRD FR-Z1). */
export function localDate(now: Date = new Date()): string {
  const month = String(now.getMonth() + 1).padStart(2, '0');
  const day = String(now.getDate()).padStart(2, '0');
  return `${now.getFullYear()}-${month}-${day}`;
}

export function shuffle<T>(items: readonly T[], random: Random): T[] {
  const result = [...items];
  for (let i = result.length - 1; i > 0; i--) {
    const j = Math.floor(random() * (i + 1));
    [result[i], result[j]] = [result[j], result[i]];
  }
  return result;
}

/**
 * Which topic fills each slot (PRD FR-D1). Taking the shuffled topics in turn spreads them as evenly as
 * possible and, because slots of equal difficulty sit next to each other, never gives one topic two of them
 * when there are at least two topics.
 */
export function planTopics(interests: readonly number[], random: Random): number[] {
  const topics = shuffle([...new Set(interests)], random).slice(0, GAME_CONFIG.daily.slots.length);
  if (topics.length === 0) {
    throw new Error('At least one topic is required.');
  }
  return GAME_CONFIG.daily.slots.map((_, i) => topics[i % topics.length]);
}

/**
 * A question the player hasn't had, one with an explanation if there is such a one (ADR 0005). When they
 * have had them all, the one seen longest ago.
 */
export function pickOne(pool: readonly Question[], seen: Progress['seen'], random: Random): Question | undefined {
  const unseen = pool.filter((q) => seen[q.id] === undefined);
  const explained = unseen.filter((q) => q.explanation !== '');
  let best = explained.length > 0 ? explained : unseen;
  if (best.length === 0 && pool.length > 0) {
    const oldest = pool.map((q) => seen[q.id]).sort()[0];
    best = pool.filter((q) => seen[q.id] === oldest);
  }
  return best[Math.floor(random() * best.length)];
}

export class NoQuestionsError extends Error {
  constructor() {
    super('There are no questions left for the chosen topics.');
  }
}

/** Builds a date's challenge (PRD FR-D1, FR-D2, FR-D4). */
export function composeDaily(
  questions: readonly Question[],
  progress: Progress,
  date: string,
  random: Random,
): Attempt {
  const taken = new Set(progress.hidden.map((h) => h.id));
  const planned = planTopics(progress.interests, random);

  const slots = planned.map((topicId, i): Slot => {
    const difficulty: Difficulty = GAME_CONFIG.daily.slots[i];
    // If the planned topic has nothing usable, another chosen topic fills in; only then another difficulty.
    const topics = [topicId, ...shuffle(progress.interests.filter((t) => t !== topicId), random)];
    const find = (sameDifficulty: boolean) => {
      for (const topic of topics) {
        const pool = questions.filter(
          (q) => q.topicId === topic && !taken.has(q.id) && (!sameDifficulty || q.difficulty === difficulty),
        );
        const picked = pickOne(pool, progress.seen, random);
        if (picked) {
          return picked;
        }
      }
      return undefined;
    };

    const question = find(true) ?? find(false);
    if (!question) {
      throw new NoQuestionsError();
    }
    taken.add(question.id);
    return toSlot(question, random);
  });

  return { date, status: 'inProgress', slots };
}

export function toSlot(question: Question, random: Random): Slot {
  const indexes = question.options.map((_, i) => i);
  // Multiple-choice options are shuffled; True/False keeps its natural order (FR-D4).
  const order = question.type === 'multipleChoice' ? shuffle(indexes, random) : indexes;
  return {
    questionId: question.id,
    topicId: question.topicId,
    difficulty: question.difficulty,
    prompt: question.prompt,
    options: order.map((i) => question.options[i]),
    correct: order.indexOf(question.correct),
    explanation: question.explanation,
    shownAt: null,
    answer: null,
  };
}

/** points = base × (1 + bonus × share of time left), rounded; 0 when wrong (PRD FR-D9). */
export function points(difficulty: Difficulty, isCorrect: boolean, elapsedMs: number): number {
  if (!isCorrect) {
    return 0;
  }
  const left = Math.min(1, Math.max(0, (TIME_LIMIT_MS - elapsedMs) / TIME_LIMIT_MS));
  return Math.round(GAME_CONFIG.scoring.basePoints[difficulty] * (1 + GAME_CONFIG.scoring.speedBonusMax * left));
}

/** The best possible daily score: every slot right and instant (675 with the defaults). */
export function maxScore(): number {
  return GAME_CONFIG.daily.slots.reduce((sum, difficulty) => sum + points(difficulty, true, 0), 0);
}

/** How long each question of this attempt allows (PRD FR-D5). */
export function timeLimitMs(attempt: Attempt): number {
  return attempt.extendedTime ? TIME_LIMIT_MS * GAME_CONFIG.daily.extendedTimeFactor : TIME_LIMIT_MS;
}

/** The first unanswered slot, or -1 when all are answered. */
export function currentSlotIndex(attempt: Attempt): number {
  return attempt.slots.findIndex((s) => s.answer === null);
}

/**
 * Records an answer to the current question, or a timeout when `choice` is null or the time has run out.
 * Anything else (an answered slot, a finished attempt, a question not shown yet) changes nothing.
 */
export function recordAnswer(attempt: Attempt, slotIndex: number, choice: number | null, now: number): boolean {
  const slot = attempt.slots[slotIndex];
  if (attempt.status !== 'inProgress' || slotIndex !== currentSlotIndex(attempt) || slot.shownAt === null) {
    return false;
  }

  const elapsed = Math.max(0, now - slot.shownAt);
  const limit = timeLimitMs(attempt);
  const timedOut = choice === null || elapsed > limit;
  const elapsedMs = Math.min(elapsed, limit);
  const isCorrect = !timedOut && choice === slot.correct;
  slot.answer = {
    choice: timedOut ? null : choice,
    isCorrect,
    timedOut,
    elapsedMs,
    points: points(slot.difficulty, isCorrect, elapsedMs),
  };

  if (attempt.slots.every((s) => s.answer !== null)) {
    attempt.status = 'completed';
  }
  return true;
}

/**
 * A question whose time ran out while the app was closed counts as a timeout, so the player carries on with
 * the next one (PRD FR-D7). Returns true when something changed.
 */
export function expireOverdue(attempt: Attempt, now: number): boolean {
  const index = currentSlotIndex(attempt);
  const shownAt = attempt.slots[index]?.shownAt;
  if (shownAt === null || shownAt === undefined || now - shownAt <= timeLimitMs(attempt)) {
    return false;
  }
  return recordAnswer(attempt, index, null, now);
}

/** A challenge still unfinished when its date ended is closed as incomplete (PRD FR-D7). */
export function closeStale(progress: Progress, today: string): boolean {
  const stale = Object.values(progress.attempts).filter((a) => a.status === 'inProgress' && a.date < today);
  for (const attempt of stale) {
    attempt.status = 'incomplete';
  }
  return stale.length > 0;
}

export function score(attempt: Attempt): number {
  return attempt.slots.reduce((sum, s) => sum + (s.answer?.points ?? 0), 0);
}

export function correctCount(attempt: Attempt): number {
  return attempt.slots.filter((s) => s.answer?.isCorrect).length;
}
