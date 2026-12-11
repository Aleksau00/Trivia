import { NoQuestionsError, pickOne, planTopics, Random, shuffle, toSlot } from './daily-engine';
import { GAME_CONFIG } from './game-config';
import type { PracticeRound, PracticeSlot, Progress, Question, ReviewItem } from './model';

/** The date `days` after a yyyy-MM-dd date. Counted in UTC, so a clock change can't skip or repeat a day. */
export function addDays(date: string, days: number): string {
  const result = new Date(`${date}T00:00:00Z`);
  result.setUTCDate(result.getUTCDate() + days);
  return result.toISOString().slice(0, 10);
}

function waitingAt(step: number, date: string): ReviewItem {
  return { step, due: addDays(date, GAME_CONFIG.review.intervalsDays[step]) };
}

/**
 * Updates mistake review after any answer, daily or practice (PRD §5.4). A wrong answer starts the question
 * at the first interval. A right one moves a due item to the next interval, and after the last it is learned.
 */
export function recordReview(progress: Progress, questionId: number, isCorrect: boolean, date: string): void {
  if (!isCorrect) {
    progress.review[questionId] = waitingAt(0, date);
    return;
  }
  const item = progress.review[questionId];
  if (!item || item.due > date) {
    return;
  }
  if (item.step + 1 < GAME_CONFIG.review.intervalsDays.length) {
    progress.review[questionId] = waitingAt(item.step + 1, date);
  } else {
    delete progress.review[questionId];
    progress.learnedCount++;
  }
}

/** The review items for progress saved before there were any: every wrong answer in a past daily. */
export function reviewFromAttempts(progress: Progress): Progress['review'] {
  const hidden = new Set(progress.hidden.map((h) => h.id));
  const review: Progress['review'] = {};
  for (const attempt of Object.values(progress.attempts).sort((a, b) => a.date.localeCompare(b.date))) {
    for (const slot of attempt.slots) {
      if (slot.answer && !slot.answer.isCorrect && !hidden.has(slot.questionId)) {
        review[slot.questionId] = waitingAt(0, attempt.date);
      }
    }
  }
  return review;
}

/** Questions of today's unfinished daily, which practice must not give away. */
function reservedForDaily(progress: Progress, date: string): Set<number> {
  const attempt = progress.attempts[date];
  return new Set(attempt?.status === 'inProgress' ? attempt.slots.map((s) => s.questionId) : []);
}

/** The mistakes that can come back on `date`, from the chosen topics (FR-T3), longest overdue first. */
export function dueReviews(questions: readonly Question[], progress: Progress, date: string): Question[] {
  const excluded = reservedForDaily(progress, date);
  progress.hidden.forEach((h) => excluded.add(h.id));
  const due = (q: Question) => progress.review[q.id].due;
  return questions
    .filter((q) => progress.interests.includes(q.topicId) && !excluded.has(q.id))
    .filter((q) => progress.review[q.id] !== undefined && due(q) <= date)
    .sort((a, b) => due(a).localeCompare(due(b)));
}

/**
 * Builds a practice round (PRD FR-P1, FR-P3): up to two due mistakes, each in a slot of its difficulty, and
 * for the other slots questions picked as for the daily. `topicId` null means "My mix".
 */
export function composePractice(
  questions: readonly Question[],
  progress: Progress,
  topicId: number | null,
  date: string,
  random: Random,
): PracticeRound {
  if (topicId !== null && !progress.interests.includes(topicId)) {
    throw new Error('That is not one of your topics.');
  }
  const difficulties = GAME_CONFIG.practice.slots;
  const allowed = topicId === null ? progress.interests : [topicId];
  const taken = reservedForDaily(progress, date);
  progress.hidden.forEach((h) => taken.add(h.id));
  const slots: (PracticeSlot | undefined)[] = difficulties.map(() => undefined);

  const place = (index: number, question: Question, isReview: boolean) => {
    const { questionId, difficulty, prompt, options, correct, explanation } = toSlot(question, random);
    slots[index] = {
      questionId,
      topicId: question.topicId,
      difficulty,
      prompt,
      options,
      correct,
      explanation,
      isReview,
      choice: null,
    };
    taken.add(question.id);
  };

  let reviews = 0;
  for (const question of dueReviews(questions, progress, date)) {
    if (reviews === GAME_CONFIG.practice.maxReviewItems) {
      break;
    }
    const index = difficulties.findIndex((d, i) => d === question.difficulty && !slots[i]);
    if (index !== -1 && allowed.includes(question.topicId)) {
      place(index, question, true);
      reviews++;
    }
  }

  const planned = planTopics(allowed, random);
  difficulties.forEach((difficulty, i) => {
    if (slots[i]) {
      return;
    }
    const first = planned[i % planned.length];
    const topics = [first, ...shuffle(allowed.filter((t) => t !== first), random)];
    const find = (sameDifficulty: boolean, waitingForReview: boolean) => {
      for (const topic of topics) {
        const pool = questions.filter(
          (q) =>
            q.topicId === topic &&
            !taken.has(q.id) &&
            (!sameDifficulty || q.difficulty === difficulty) &&
            (waitingForReview || !progress.review[q.id]),
        );
        const picked = pickOne(pool, progress.seen, random);
        if (picked) {
          return picked;
        }
      }
      return undefined;
    };

    // Mistakes keep to their review schedule unless there is nothing else left to ask.
    const question = find(true, false) ?? find(false, false) ?? find(true, true) ?? find(false, true);
    if (!question) {
      throw new NoQuestionsError();
    }
    place(i, question, progress.review[question.id] !== undefined);
  });

  return { topicId, slots: slots as PracticeSlot[] };
}

/** The first unanswered slot, or -1 when the round is finished. */
export function currentPracticeIndex(round: PracticeRound): number {
  return round.slots.findIndex((s) => s.choice === null);
}

/** XP for each correct answer, plus a bonus for a perfect round (PRD FR-P5). */
export function roundXp(round: PracticeRound): number {
  const correct = round.slots.filter((s) => s.choice === s.correct).length;
  const bonus = correct === round.slots.length ? GAME_CONFIG.xp.practicePerfectBonus : 0;
  return correct * GAME_CONFIG.xp.practicePerCorrect + bonus;
}

/** Answers the current practice question. Anything else changes nothing and returns false. */
export function answerPractice(progress: Progress, slotIndex: number, choice: number, date: string): boolean {
  const round = progress.practiceRound;
  if (!round || slotIndex !== currentPracticeIndex(round)) {
    return false;
  }
  const slot = round.slots[slotIndex];
  slot.choice = choice;
  recordReview(progress, slot.questionId, choice === slot.correct, date);
  const day = (progress.practiceLog[date] ??= {});
  const tally = (day[slot.topicId] ??= { answered: 0, correct: 0, mastery: 0 });
  tally.answered++;
  if (choice === slot.correct) {
    tally.correct++;
    tally.mastery += GAME_CONFIG.mastery.points[slot.difficulty];
  }
  if (currentPracticeIndex(round) === -1) {
    progress.practiceRoundsCompleted++;
    progress.practiceXp += roundXp(round);
  }
  return true;
}
