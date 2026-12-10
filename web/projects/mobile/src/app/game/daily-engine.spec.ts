import {
  closeStale,
  composeDaily,
  expireOverdue,
  localDate,
  maxScore,
  NoQuestionsError,
  points,
  recordAnswer,
  score,
} from './daily-engine';
import { Attempt, emptyProgress, Progress } from './model';
import { seededRandom, testBank } from './testing';

const bank = testBank();
const withTopics = (interests: number[]): Progress => ({ ...emptyProgress(), interests });
const compose = (progress: Progress, seed = 1) =>
  composeDaily(bank.questions, progress, '2026-12-10', seededRandom(seed));

describe('composing the daily (FR-D1)', () => {
  it('gives a valid E, E, M, M, H quiz from only the chosen topics, for all 255 combinations', () => {
    for (let mask = 1; mask < 256; mask++) {
      const interests = [1, 2, 3, 4, 5, 6, 7, 8].filter((id) => mask & (1 << (id - 1)));
      const { slots } = compose(withTopics(interests), mask);

      expect(slots.map((s) => s.difficulty)).toEqual(['easy', 'easy', 'medium', 'medium', 'hard']);
      expect(slots.every((s) => interests.includes(s.topicId))).toBe(true);
      expect(new Set(slots.map((s) => s.questionId)).size).toBe(5);

      // Spread as evenly as possible, and never two of the same difficulty for one topic.
      const counts = interests.map((t) => slots.filter((s) => s.topicId === t).length);
      if (interests.length >= 5) {
        expect(new Set(slots.map((s) => s.topicId)).size).toBe(5);
      } else {
        expect(Math.max(...counts) - Math.min(...counts)).toBeLessThanOrEqual(1);
      }
      if (interests.length >= 2) {
        expect(new Set(slots.map((s) => `${s.topicId}:${s.difficulty}`)).size).toBe(5);
      }
    }
  });

  it('keeps the right answer right after shuffling the options (FR-D4)', () => {
    for (const slot of compose(withTopics([1, 2])).slots) {
      expect(slot.options[slot.correct]).toBe(`Right ${slot.questionId}`);
    }
  });

  it('picks questions the player has not had, then the ones seen longest ago', () => {
    const progress = withTopics([1]);
    const hard = bank.questions.filter((q) => q.topicId === 1 && q.difficulty === 'hard');
    progress.seen = { [hard[0].id]: '2026-12-01', [hard[1].id]: '2026-12-02', [hard[2].id]: '2026-12-03' };
    expect(compose(progress).slots[4].questionId).toBe(hard[3].id);

    progress.seen[hard[3].id] = '2026-12-04';
    expect(compose(progress).slots[4].questionId).toBe(hard[0].id);
  });

  it('asks questions with an explanation first, but never repeats one just for that', () => {
    const hard = bank.questions.filter((q) => q.topicId === 1 && q.difficulty === 'hard');
    const questions = bank.questions.map((q) => ({ ...q, explanation: q.id === hard[2].id ? 'Why.' : '' }));
    const progress = withTopics([1]);
    const hardPick = (seed: number) => composeDaily(questions, progress, '2026-12-10', seededRandom(seed)).slots[4];

    for (let seed = 1; seed <= 10; seed++) {
      expect(hardPick(seed).questionId).toBe(hard[2].id);
    }

    progress.seen = { [hard[2].id]: '2026-12-01' };
    for (let seed = 1; seed <= 10; seed++) {
      expect(hardPick(seed).questionId).not.toBe(hard[2].id);
    }
  });

  it('never picks a hidden question (FR-R1)', () => {
    const progress = withTopics([1]);
    const hard = bank.questions.filter((q) => q.topicId === 1 && q.difficulty === 'hard');
    progress.hidden = hard.slice(0, 3).map((q) => ({ id: q.id, prompt: q.prompt, answer: '' }));

    for (let seed = 1; seed <= 10; seed++) {
      expect(compose(progress, seed).slots[4].questionId).toBe(hard[3].id);
    }
  });

  it('lets another chosen topic fill a slot its topic has no question for', () => {
    const questions = bank.questions.filter((q) => !(q.topicId === 1 && q.difficulty === 'hard'));

    for (let seed = 1; seed <= 10; seed++) {
      const { slots } = composeDaily(questions, withTopics([1, 2]), '2026-12-10', seededRandom(seed));
      expect(slots[4].topicId).toBe(2);
      expect(slots[4].difficulty).toBe('hard');
    }
  });

  it('says so when there is nothing to ask', () => {
    expect(() => composeDaily([], withTopics([1]), '2026-12-10', seededRandom(1))).toThrow(NoQuestionsError);
  });
});

describe('scoring (FR-D9)', () => {
  it('scores 675 for a perfect instant run and 450 at the buzzer', () => {
    const slots = ['easy', 'easy', 'medium', 'medium', 'hard'] as const;
    expect(maxScore()).toBe(675);
    expect(slots.reduce((sum, d) => sum + points(d, true, 20_000), 0)).toBe(450);
  });

  it('adds a speed bonus for time left and gives nothing for a wrong answer', () => {
    expect(points('medium', true, 10_000)).toBe(125);
    expect(points('hard', false, 0)).toBe(0);
  });
});

describe('answering', () => {
  const shown = (): Attempt => {
    const attempt = compose(withTopics([1, 2, 3]));
    attempt.slots[0].shownAt = 1_000;
    return attempt;
  };

  it('records the answer once', () => {
    const attempt = shown();
    const right = attempt.slots[0].correct;

    expect(recordAnswer(attempt, 0, right, 6_000)).toBe(true);
    expect(recordAnswer(attempt, 0, (right + 1) % 4, 7_000)).toBe(false);

    expect(attempt.slots[0].answer).toMatchObject({ isCorrect: true, elapsedMs: 5_000, points: 69 });
    expect(score(attempt)).toBe(69);
  });

  it('counts an answer after 20 seconds as a timeout (FR-D5)', () => {
    const attempt = shown();

    recordAnswer(attempt, 0, attempt.slots[0].correct, 21_001);

    expect(attempt.slots[0].answer).toMatchObject({ timedOut: true, isCorrect: false, choice: null, points: 0 });
  });

  it('refuses a question that has not been shown', () => {
    const attempt = shown();

    expect(recordAnswer(attempt, 1, 0, 2_000)).toBe(false);
  });

  it('completes the attempt after the fifth answer', () => {
    const attempt = compose(withTopics([1]));
    attempt.slots.forEach((slot, i) => {
      slot.shownAt = 0;
      recordAnswer(attempt, i, slot.correct, 0);
    });

    expect(attempt.status).toBe('completed');
    expect(score(attempt)).toBe(675);
  });

  it('expires a question only once its time has passed (FR-D7)', () => {
    const attempt = shown();

    expect(expireOverdue(attempt, 21_000)).toBe(false);
    expect(expireOverdue(attempt, 21_001)).toBe(true);
    expect(attempt.slots[0].answer?.timedOut).toBe(true);
    // The next question hasn't been shown, so its clock isn't running.
    expect(expireOverdue(attempt, 999_999)).toBe(false);
  });
});

describe('the day boundary (FR-Z1, FR-D7)', () => {
  it("uses the phone's local calendar date", () => {
    expect(localDate(new Date(2026, 0, 5, 23, 59))).toBe('2026-01-05');
    expect(localDate(new Date(2026, 0, 6, 0, 0))).toBe('2026-01-06');
  });

  it('closes an unfinished earlier day and leaves today alone', () => {
    const progress = withTopics([1]);
    progress.attempts['2026-12-09'] = { ...compose(progress), date: '2026-12-09' };
    progress.attempts['2026-12-10'] = compose(progress);

    expect(closeStale(progress, '2026-12-10')).toBe(true);

    expect(progress.attempts['2026-12-09'].status).toBe('incomplete');
    expect(progress.attempts['2026-12-10'].status).toBe('inProgress');
  });
});
