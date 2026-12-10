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
    expect(await reopened.today()).toMatchObject({ status: 'completed', score: 675, correctCount: 5 });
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

  it('sets unreadable saved data aside instead of overwriting it', async () => {
    store.saved = 'not json';
    const game = openApp();

    await game.saveInterests([1]);

    expect(store.aside).toBe('not json');
    expect(game.interests()).toEqual([1]);
  });
});
