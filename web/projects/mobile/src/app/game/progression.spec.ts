import { emptyProgress, Attempt, Progress } from './model';
import { addDays } from './practice-engine';
import { dailyXp, earnedBy, levelFor, progression, streak } from './progression';

/** A finished daily with `right` of its 5 questions correct, each worth 100 points. */
function attempt(date: string, right = 5): Attempt {
  return {
    date,
    status: 'completed',
    slots: [0, 1, 2, 3, 4].map((i) => ({
      questionId: i,
      topicId: 1,
      difficulty: 'easy',
      prompt: '',
      options: ['a', 'b'],
      correct: 0,
      explanation: '',
      shownAt: 1,
      answer: {
        choice: 0,
        isCorrect: i < right,
        timedOut: false,
        elapsedMs: 10_000,
        points: i < right ? 100 : 0,
      },
    })),
  };
}

function played(...offsets: number[]): Progress {
  const progress = emptyProgress();
  for (const offset of offsets) {
    const date = addDays('2026-01-01', offset);
    progress.attempts[date] = attempt(date);
  }
  return progress;
}

const day = (offset: number) => addDays('2026-01-01', offset);
const range = (n: number) => Array.from({ length: n }, (_, i) => i);

describe('streak', () => {
  it('counts days in a row, and today does not break it until it is over (FR-S1)', () => {
    expect(streak(played(0, 1, 2).attempts, day(2)).current).toBe(3);
    expect(streak(played(0, 1, 2).attempts, day(3)).current).toBe(3);
    expect(streak(played(0, 1, 2).attempts, day(4))).toMatchObject({ current: 0, longest: 3 });
  });

  it('earns a freeze every 7 days and uses it for a missed day (FR-S2)', () => {
    const result = streak(played(...range(7), 8).attempts, day(8));

    expect(result).toMatchObject({ current: 8, freezes: 0, freezesUsed: 1 });
    expect(result.days[day(7)]).toBe('frozen');
  });

  it('never holds more than 2 freezes', () => {
    expect(streak(played(...range(28)).attempts, day(27)).freezes).toBe(2);
  });
});

describe('XP and levels', () => {
  it('gives a daily a tenth of its score plus 10', () => {
    expect(dailyXp(attempt(day(0)))).toBe(60);
  });

  it('needs 100 × L XP to leave level L', () => {
    expect(levelFor(99).level).toBe(1);
    expect(levelFor(100).level).toBe(2);
    expect(levelFor(300)).toEqual({ level: 3, into: 0, needed: 300 });
  });
});

describe('achievements', () => {
  it('unlocks from history and reports what today added', () => {
    const progress = played(0, 1, 2);

    const earned = progression(progress, day(2))
      .achievements.filter((a) => a.earned)
      .map((a) => a.id);

    expect(earned).toEqual(['first-steps', 'perfect-day', 'warming-up']);
    expect(earnedBy(progress, day(2)).map((a) => a.id)).toEqual(['warming-up']);
  });

  it('ranks a topic by weighted right answers (§6.3)', () => {
    const topic = progression(played(...range(5)), day(4)).topics.get(1)!;

    expect(topic).toMatchObject({
      answered: 25,
      correct: 25,
      mastery: 25,
      rank: 'Apprentice',
      nextRankAt: 75,
    });
  });
});
