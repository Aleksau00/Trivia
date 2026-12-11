import { TestBed } from '@angular/core/testing';
import { GameService, QuestionView } from './game.service';
import { PROGRESS_STORE } from './progress-store';
import { QUESTION_BANK } from './question-bank';
import { MemoryStore, testBank } from './testing';

describe('GameService', () => {
  const bank = testBank();
  let store: MemoryStore;

  /** A fresh service over the same saved data, as after closing and reopening the app. */
  function openApp(): GameService {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        { provide: QUESTION_BANK, useValue: async () => bank },
        { provide: PROGRESS_STORE, useValue: store },
      ],
    });
    return TestBed.inject(GameService);
  }

  async function question(game: GameService): Promise<QuestionView> {
    const next = await game.nextQuestion();
    if (next.kind !== 'question') {
      throw new Error(`expected a question, got ${next.kind}`);
    }
    return next.question;
  }

  /** The test bank's right answers all start with "Right". */
  const rightIndex = (q: QuestionView) => q.options.findIndex((o) => o.startsWith('Right'));

  beforeEach(() => {
    store = new MemoryStore();
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 10, 12, 0, 0));
  });

  afterEach(() => vi.useRealTimers());

  it('plays a whole daily and remembers it', async () => {
    const game = openApp();
    await game.saveInterests([2, 1]);
    expect((await game.today()).status).toBe('notStarted');

    await game.start();
    for (let i = 0; i < 5; i++) {
      const q = await question(game);
      expect(q.slotIndex).toBe(i);
      const result = await game.answer(q.date, q.slotIndex, rightIndex(q));
      expect(result.isCorrect).toBe(true);
      expect(result.attemptFinished).toBe(i === 4);
    }

    const reopened = openApp();
    expect(await reopened.today()).toMatchObject({
      status: 'completed',
      score: 675,
      correctCount: 5,
    });
    expect((await reopened.result('2026-12-10'))?.slots).toHaveLength(5);
    expect(reopened.interests()).toEqual([1, 2]);
    expect(await reopened.nextQuestion()).toEqual({ kind: 'finished' });
  });

  it('allows one attempt a day (FR-D3)', async () => {
    const game = openApp();
    await game.saveInterests([1]);
    await game.start();
    const first = await question(game);

    await game.start();

    expect((await question(game)).prompt).toBe(first.prompt);
  });

  it('keeps the timer running while the app is closed (FR-D7)', async () => {
    const game = openApp();
    await game.saveInterests([1]);
    await game.start();
    const first = await question(game);

    vi.setSystemTime(Date.now() + 5_000);
    expect(await question(openApp())).toMatchObject({ prompt: first.prompt, remainingMs: 15_000 });

    vi.setSystemTime(Date.now() + 60_000);
    const later = openApp();
    expect((await question(later)).slotIndex).toBe(1);
    expect((await later.today()).answeredCount).toBe(1);
  });

  it('closes yesterday as incomplete and offers a new challenge with new questions', async () => {
    const game = openApp();
    await game.saveInterests([1]);
    await game.start();
    const first = await question(game);

    vi.setSystemTime(new Date(2026, 11, 11, 8, 0, 0));
    const next = openApp();

    expect((await next.today()).status).toBe('notStarted');
    expect((await next.result('2026-12-10'))?.status).toBe('incomplete');
    await next.start();
    expect((await question(next)).prompt).not.toBe(first.prompt);
  });

  it('hides a question reported as wrong (FR-R1)', async () => {
    const game = openApp();
    await game.saveInterests([1]);
    await game.start();
    const q = await question(game);
    await game.answer(q.date, 0, null);

    await game.hide(q.date, 0);
    await game.hide(q.date, 0);

    const reopened = openApp();
    await reopened.ready();
    expect(reopened.hidden().map((h) => h.prompt)).toEqual([q.prompt]);
  });

  it('brings a wrong daily answer back in practice the next day (FR-P3)', async () => {
    const game = openApp();
    await game.saveInterests([1]);
    await game.start();
    const missed = await question(game);
    await game.answer(missed.date, 0, null);
    expect((await game.practiceSummary()).dueCount).toBe(0);

    vi.setSystemTime(new Date(2026, 11, 11, 8, 0, 0));
    const next = openApp();

    expect(await next.practiceSummary()).toMatchObject({ dueCount: 1, dueByTopic: { 1: 1 } });
    await next.startPractice(null);
    const round = JSON.parse(store.saved!).practiceRound;
    expect(round.slots.filter((s: { isReview: boolean }) => s.isReview)).toMatchObject([
      { prompt: missed.prompt },
    ]);
  });

  it('counts a daily question that timed out while the app was closed as a mistake', async () => {
    const game = openApp();
    await game.saveInterests([1]);
    await game.start();
    await question(game);

    vi.setSystemTime(new Date(2026, 11, 10, 13, 0, 0));
    await openApp().today();

    expect(Object.keys(JSON.parse(store.saved!).review)).toHaveLength(1);
  });

  it('resumes a practice round after the app is closed, then reports the result', async () => {
    const game = openApp();
    await game.saveInterests([1]);
    await game.startPractice(1);

    async function answerRight(app: GameService): Promise<number> {
      const next = await app.nextPracticeQuestion();
      if (next.kind !== 'question') {
        throw new Error(`expected a question, got ${next.kind}`);
      }
      const { slotIndex, options } = next.question;
      await app.answerPractice(
        slotIndex,
        options.findIndex((o) => o.startsWith('Right')),
      );
      return slotIndex;
    }
    await answerRight(game);

    const reopened = openApp();
    expect((await reopened.practiceSummary()).unfinished).toEqual({
      topicId: 1,
      answeredCount: 1,
      questionCount: 5,
    });
    for (let i = 1; i < 5; i++) {
      expect(await answerRight(reopened)).toBe(i);
    }

    expect(await reopened.nextPracticeQuestion()).toMatchObject({
      kind: 'finished',
      result: { correctCount: 5, xp: 30 },
    });
    expect((await reopened.practiceSummary()).unfinished).toBeNull();
    expect((await reopened.today()).status).toBe('notStarted');
  });

  it('drops an open practice round when its topic is deselected (FR-T3)', async () => {
    const game = openApp();
    await game.saveInterests([1, 2]);
    await game.startPractice(1);

    await game.saveInterests([2]);

    expect(await game.nextPracticeQuestion()).toEqual({ kind: 'notStarted' });
  });

  it('loads progress saved before practice existed and keeps all of it (PRD §13.3)', async () => {
    const answer = { choice: 1, isCorrect: false, timedOut: false, elapsedMs: 5, points: 0 };
    const slot = {
      questionId: 1,
      topicId: 1,
      difficulty: 'easy',
      prompt: 'Question 1',
      options: ['Right 1', 'Wrong A'],
      correct: 0,
      explanation: '',
      shownAt: 1,
      answer,
    };
    const old = {
      version: 1,
      interests: [1],
      attempts: { '2026-12-09': { date: '2026-12-09', status: 'completed', slots: [slot] } },
      seen: { 1: '2026-12-09' },
      hidden: [{ id: 2, prompt: 'Question 2', answer: 'Right 2' }],
    };
    store.saved = JSON.stringify(old);
    const game = openApp();

    expect((await game.practiceSummary()).dueCount).toBe(1);
    await game.startPractice(null);

    expect(JSON.parse(store.saved!)).toMatchObject(old);
    expect(store.aside).toBeNull();
  });

  it('sets unreadable saved data aside instead of overwriting it', async () => {
    store.saved = 'not json';
    const game = openApp();

    await game.saveInterests([1]);

    expect(store.aside).toBe('not json');
    expect(game.interests()).toEqual([1]);
  });

  it('remembers that sounds were switched off, and defaults to on for older saves', async () => {
    store.saved = JSON.stringify({
      version: 1,
      interests: [1],
      attempts: {},
      seen: {},
      hidden: [],
    });
    const game = openApp();
    await game.ready();
    expect(game.soundsOn()).toBe(true);

    await game.setSounds(false);

    const reopened = openApp();
    await reopened.ready();
    expect(reopened.soundsOn()).toBe(false);
  });
});

describe('backup', () => {
  it('restores a saved backup and refuses anything else', async () => {
    const open = () => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        providers: [
          { provide: QUESTION_BANK, useValue: async () => testBank() },
          { provide: PROGRESS_STORE, useValue: new MemoryStore() },
        ],
      });
      return TestBed.inject(GameService);
    };
    const old = open();
    await old.saveInterests([3]);
    const backup = await old.backup();
    const fresh = open();

    expect(await fresh.restore('not a backup')).toBe(false);
    expect(await fresh.restore(backup)).toBe(true);
    expect(fresh.interests()).toEqual([3]);
  });

  it('gives half as long again with extra time on (FR-D5)', async () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        { provide: QUESTION_BANK, useValue: async () => testBank() },
        { provide: PROGRESS_STORE, useValue: new MemoryStore() },
      ],
    });
    const game = TestBed.inject(GameService);
    await game.saveInterests([1]);
    await game.setExtendedTime(true);
    await game.start();

    const next = await game.nextQuestion();

    expect(next.kind === 'question' && next.question.timeLimitMs).toBe(30_000);
  });
});
