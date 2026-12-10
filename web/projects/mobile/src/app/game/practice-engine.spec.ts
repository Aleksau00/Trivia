import { NoQuestionsError } from './daily-engine';
import { emptyProgress, Progress, Question } from './model';
import {
  addDays,
  answerPractice,
  composePractice,
  dueReviews,
  recordReview,
  reviewFromAttempts,
  roundXp,
} from './practice-engine';
import { seededRandom, testBank } from './testing';

describe('practice engine', () => {
  const { questions } = testBank();
  const today = '2026-12-10';

  const progressWith = (...interests: number[]): Progress => ({ ...emptyProgress(), interests });
  const compose = (progress: Progress, topicId: number | null = null, seed = 1, bank: Question[] = questions) =>
    composePractice(bank, progress, topicId, today, seededRandom(seed));
  const idsOf = (topicId: number, difficulty: string) =>
    questions.filter((q) => q.topicId === topicId && q.difficulty === difficulty).map((q) => q.id);
  const makeDue = (progress: Progress, ids: number[], due = today) =>
    ids.forEach((id) => (progress.review[id] = { step: 0, due }));

  it('adds days across months and years', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2027-02-22', 7)).toBe('2027-03-01');
  });

  it('brings a mistake back after 1, 3, 7 and 14 days, then counts it as learned (FR-P3)', () => {
    const progress = progressWith(1);
    recordReview(progress, 5, false, today);
    let date = today;
    for (const days of [1, 3, 7, 14]) {
      date = addDays(date, days);
      expect(progress.review[5].due).toBe(date);
      recordReview(progress, 5, true, date);
    }
    expect(progress.review[5]).toBeUndefined();
    expect(progress.learnedCount).toBe(1);
  });

  it('starts over when a mistake is made again, and ignores an early right answer', () => {
    const progress = progressWith(1);
    progress.review[5] = { step: 2, due: '2026-12-15' };

    recordReview(progress, 5, true, today);
    expect(progress.review[5]).toEqual({ step: 2, due: '2026-12-15' });

    recordReview(progress, 5, false, today);
    expect(progress.review[5]).toEqual({ step: 0, due: '2026-12-11' });
  });

  it('builds five different questions, easy to hard, from your topics (FR-P1, FR-T3)', () => {
    for (let seed = 1; seed <= 50; seed++) {
      const round = compose(progressWith(2, 5, 7), null, seed);

      expect(round.slots.map((s) => s.difficulty)).toEqual(['easy', 'easy', 'medium', 'medium', 'hard']);
      expect(round.slots.every((s) => [2, 5, 7].includes(s.topicId))).toBe(true);
      expect(new Set(round.slots.map((s) => s.questionId)).size).toBe(5);
    }
  });

  it('keeps a topic round to that topic, and refuses a topic you did not pick', () => {
    expect(compose(progressWith(2, 5), 5).slots.every((s) => s.topicId === 5)).toBe(true);
    expect(() => compose(progressWith(2, 5), 3)).toThrow();
  });

  it('includes at most two due mistakes, the longest overdue first (FR-P3)', () => {
    const progress = progressWith(1);
    const [easy] = idsOf(1, 'easy');
    const [medium] = idsOf(1, 'medium');
    const [hard] = idsOf(1, 'hard');
    makeDue(progress, [easy], '2026-12-01');
    makeDue(progress, [medium], '2026-12-05');
    makeDue(progress, [hard]);

    for (let seed = 1; seed <= 20; seed++) {
      const round = compose(progress, null, seed);
      expect(round.slots.filter((s) => s.isReview).map((s) => s.questionId)).toEqual([easy, medium]);
      expect(round.slots.map((s) => s.questionId)).not.toContain(hard);
    }
  });

  it('gives each due mistake a slot of its own difficulty', () => {
    const progress = progressWith(1);
    makeDue(progress, idsOf(1, 'hard').slice(0, 2));

    const round = compose(progress);

    expect(round.slots.filter((s) => s.isReview)).toHaveLength(1);
    expect(round.slots[4].isReview).toBe(true);
  });

  it('leaves out mistakes that are not due yet, from other topics, or hidden', () => {
    const progress = progressWith(1, 2);
    const [notYet, hidden] = idsOf(1, 'easy');
    const [dropped] = idsOf(3, 'easy');
    const [otherTopic] = idsOf(2, 'easy');
    makeDue(progress, [notYet], '2026-12-11');
    makeDue(progress, [hidden, dropped, otherTopic]);
    progress.hidden = [{ id: hidden, prompt: '', answer: '' }];

    expect(dueReviews(questions, progress, today).map((q) => q.id)).toEqual([otherTopic]);
    expect(compose(progress, 1).slots.some((s) => s.isReview)).toBe(false);
  });

  it('asks unseen questions first, then the one seen longest ago', () => {
    const progress = progressWith(1);
    const hard = idsOf(1, 'hard');
    hard.forEach((id, i) => (progress.seen[id] = `2026-11-0${i + 1}`));
    expect(compose(progress).slots[4].questionId).toBe(hard[0]);

    delete progress.seen[hard[2]];
    expect(compose(progress).slots[4].questionId).toBe(hard[2]);
  });

  it('does not give away the questions of an unfinished daily', () => {
    const progress = progressWith(1);
    const [reserved] = idsOf(1, 'hard');
    makeDue(progress, [reserved]);
    progress.attempts[today] = { date: today, status: 'inProgress', slots: [{ questionId: reserved } as never] };

    for (let seed = 1; seed <= 20; seed++) {
      expect(compose(progress, null, seed).slots.map((s) => s.questionId)).not.toContain(reserved);
    }
  });

  it('reuses a mistake early only when there is nothing else, and fails when there are too few', () => {
    const five = questions.filter((q) => q.topicId === 1).slice(0, 5);
    const progress = progressWith(1);
    makeDue(progress, [five[0].id], '2026-12-20');

    expect(compose(progress, null, 1, five).slots).toHaveLength(5);
    expect(() => compose(progress, null, 1, five.slice(1))).toThrow(NoQuestionsError);
  });

  it('takes one answer per question, in order, and awards XP when the round ends (FR-P5)', () => {
    const progress = progressWith(1);
    progress.practiceRound = compose(progress);
    const { slots } = progress.practiceRound;

    expect(answerPractice(progress, 1, slots[1].correct, today)).toBe(false);
    slots.forEach((s, i) => expect(answerPractice(progress, i, s.correct, today)).toBe(true));
    expect(answerPractice(progress, 4, slots[4].correct, today)).toBe(false);

    expect(roundXp(progress.practiceRound)).toBe(30);
    expect(progress.practiceXp).toBe(30);
    expect(progress.practiceRoundsCompleted).toBe(1);
  });

  it('gives 5 XP per right answer without the bonus, and remembers the wrong ones', () => {
    const progress = progressWith(1);
    progress.practiceRound = compose(progress);
    const { slots } = progress.practiceRound;

    slots.forEach((s, i) => answerPractice(progress, i, i === 0 ? (s.correct + 1) % 4 : s.correct, today));

    expect(progress.practiceXp).toBe(20);
    expect(Object.keys(progress.review)).toEqual([String(slots[0].questionId)]);
  });

  it('turns wrong answers saved by an older version into review items', () => {
    const progress = progressWith(1);
    const slot = (questionId: number, isCorrect: boolean | null) =>
      ({ questionId, answer: isCorrect === null ? null : { isCorrect } }) as never;
    progress.attempts['2026-12-08'] = {
      date: '2026-12-08',
      status: 'incomplete',
      slots: [slot(1, false), slot(2, true), slot(3, null), slot(4, false)],
    };
    progress.hidden = [{ id: 4, prompt: '', answer: '' }];

    expect(reviewFromAttempts(progress)).toEqual({ 1: { step: 0, due: '2026-12-09' } });
  });
});
