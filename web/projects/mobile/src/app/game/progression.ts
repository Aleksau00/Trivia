/** Streaks, XP, mastery and achievements (PRD §6), all worked out from the saved history. */
import { correctCount, score } from './daily-engine';
import { GAME_CONFIG } from './game-config';
import type { Attempt, Progress, Tally } from './model';
import { addDays } from './practice-engine';

export type DayMark = 'played' | 'frozen' | 'missed';

export interface Streak {
  current: number;
  longest: number;
  freezes: number;
  freezesUsed: number;
  /** Every date from the first finished daily up to today (today only once it's done). */
  days: Record<string, DayMark>;
}

/** Days in a row at which an achievement also hands out a freeze (PRD §6.4). */
const FREEZE_REWARD_DAYS = [30, 100];

/** Replays history day by day (FR-S1, FR-S2, FR-S4). */
export function streak(attempts: Progress['attempts'], today: string): Streak {
  const result: Streak = { current: 0, longest: 0, freezes: 0, freezesUsed: 0, days: {} };
  const played = Object.values(attempts)
    .filter((a) => a.status === 'completed' && a.date <= today)
    .map((a) => a.date)
    .sort();
  if (played.length === 0) {
    return result;
  }
  const done = new Set(played);
  const { freezeCap, freezeEveryDays } = GAME_CONFIG.streak;
  const addFreeze = () => (result.freezes = Math.min(freezeCap, result.freezes + 1));

  for (let date = played[0]; date <= today; date = addDays(date, 1)) {
    if (done.has(date)) {
      result.current++;
      result.days[date] = 'played';
      if (result.current % freezeEveryDays === 0) {
        addFreeze();
      }
      if (result.current > result.longest) {
        result.longest = result.current;
        if (FREEZE_REWARD_DAYS.includes(result.current)) {
          addFreeze();
        }
      }
    } else if (date !== today) {
      // Today isn't over, so it can't be missed yet.
      if (result.current > 0 && result.freezes > 0) {
        result.freezes--;
        result.freezesUsed++;
        result.days[date] = 'frozen';
      } else {
        result.current = 0;
        result.days[date] = 'missed';
      }
    }
  }
  return result;
}

/** XP for one day's challenge; nothing while it is still being played (PRD §6.2). */
export function dailyXp(attempt: Attempt): number {
  if (attempt.status === 'inProgress') {
    return 0;
  }
  const bonus = attempt.status === 'completed' ? GAME_CONFIG.xp.dailyFinishBonus : 0;
  return Math.round(score(attempt) / GAME_CONFIG.xp.dailyScoreDivisor) + bonus;
}

export interface Level {
  level: number;
  /** XP earned since reaching this level. */
  into: number;
  /** XP this level takes in total. */
  needed: number;
}

export function levelFor(xp: number): Level {
  let level = 1;
  let into = xp;
  while (into >= GAME_CONFIG.xp.levelStep * level) {
    into -= GAME_CONFIG.xp.levelStep * level;
    level++;
  }
  return { level, into, needed: GAME_CONFIG.xp.levelStep * level };
}

export interface TopicStats extends Tally {
  topicId: number;
  recentAnswered: number;
  recentCorrect: number;
  rank: string;
  /** Mastery points where the next rank starts, or null at the top. */
  nextRankAt: number | null;
}

/** Answers per topic, from dailies and practice (PRD §6.3). */
export function topicStats(progress: Progress, today: string): Map<number, TopicStats> {
  const since = addDays(today, 1 - GAME_CONFIG.stats.recentDays);
  const topics = new Map<number, TopicStats>();
  const add = (topicId: number, date: string, tally: Tally) => {
    let stats = topics.get(topicId);
    if (!stats) {
      stats = {
        topicId,
        answered: 0,
        correct: 0,
        mastery: 0,
        recentAnswered: 0,
        recentCorrect: 0,
        rank: '',
        nextRankAt: null,
      };
      topics.set(topicId, stats);
    }
    stats.answered += tally.answered;
    stats.correct += tally.correct;
    stats.mastery += tally.mastery;
    if (date >= since) {
      stats.recentAnswered += tally.answered;
      stats.recentCorrect += tally.correct;
    }
  };

  for (const attempt of Object.values(progress.attempts)) {
    for (const slot of attempt.slots) {
      if (slot.answer) {
        const right = slot.answer.isCorrect;
        add(slot.topicId, attempt.date, {
          answered: 1,
          correct: right ? 1 : 0,
          mastery: right ? GAME_CONFIG.mastery.points[slot.difficulty] : 0,
        });
      }
    }
  }
  for (const [date, day] of Object.entries(progress.practiceLog)) {
    for (const [topicId, tally] of Object.entries(day)) {
      add(Number(topicId), date, tally);
    }
  }

  const { ranks } = GAME_CONFIG.mastery;
  for (const stats of topics.values()) {
    const next = ranks.findIndex((r) => r.from > stats.mastery);
    stats.rank = ranks[next === -1 ? ranks.length - 1 : next - 1].name;
    stats.nextRankAt = next === -1 ? null : ranks[next].from;
  }
  return topics;
}

export interface Achievement {
  id: string;
  name: string;
  description: string;
  xp: number;
  earned: boolean;
}

export interface Progression {
  streak: Streak;
  xp: number;
  level: Level;
  topics: Map<number, TopicStats>;
  achievements: Achievement[];
}

export function progression(progress: Progress, today: string): Progression {
  const run = streak(progress.attempts, today);
  const topics = topicStats(progress, today);
  const completed = Object.values(progress.attempts).filter((a) => a.status === 'completed');
  const perfect = completed.filter((a) => correctCount(a) === a.slots.length);
  const stats = [...topics.values()];
  const hardRight = Object.values(progress.attempts)
    .flatMap((a) => a.slots)
    .filter((s) => s.difficulty === 'hard' && s.answer?.isCorrect).length;
  const elapsed = (a: Attempt) => a.slots.reduce((sum, s) => sum + (s.answer?.elapsedMs ?? 0), 0);

  const list = (
    [
      ['first-steps', 'First Steps', 'Finish your first Daily Challenge', 25, completed.length > 0],
      ['perfect-day', 'Perfect Day', 'Get 5 out of 5 in a Daily Challenge', 50, perfect.length > 0],
      [
        'lightning',
        'Lightning Round',
        'A perfect daily in under 30 seconds',
        100,
        perfect.some((a) => elapsed(a) < 30_000),
      ],
      ['warming-up', 'Warming Up', 'Reach a 3-day streak', 25, run.longest >= 3],
      ['week-warrior', 'Week Warrior', 'Reach a 7-day streak', 50, run.longest >= 7],
      ['fortnight', 'Fortnight', 'Reach a 14-day streak', 75, run.longest >= 14],
      ['monthly-master', 'Monthly Master', 'Reach a 30-day streak', 100, run.longest >= 30],
      ['centurion', 'Centurion', 'Reach a 100-day streak', 150, run.longest >= 100],
      ['explorer', 'Explorer', 'Answer questions from 5 topics', 50, stats.length >= 5],
      [
        'specialist',
        'Specialist',
        'Get 100 right answers in one topic',
        50,
        stats.some((t) => t.correct >= 100),
      ],
      [
        'hard-hitter',
        'Hard Hitter',
        'Get the daily’s hard question right 10 times',
        50,
        hardRight >= 10,
      ],
      [
        'practice',
        'Practice Makes Perfect',
        'Complete 25 practice rounds',
        50,
        progress.practiceRoundsCompleted >= 25,
      ],
      [
        'lesson-learned',
        'Lesson Learned',
        'Learn 10 of your mistakes',
        50,
        progress.learnedCount >= 10,
      ],
      ['ice-cold', 'Ice Cold', 'Have a freeze save your streak', 25, run.freezesUsed > 0],
    ] as const
  ).map(([id, name, description, xp, earned]): Achievement => ({
    id,
    name,
    description,
    xp,
    earned,
  }));

  let xp =
    Object.values(progress.attempts).reduce((sum, a) => sum + dailyXp(a), 0) +
    progress.practiceXp +
    list.filter((a) => a.earned).reduce((sum, a) => sum + a.xp, 0);

  // Level achievements come last: their own XP counts towards the next one.
  for (const [id, name, level, reward] of [
    ['rising-star', 'Rising Star', 10, 50],
    ['veteran', 'Veteran', 25, 100],
  ] as const) {
    const earned = levelFor(xp).level >= level;
    list.push({ id, name, description: `Reach level ${level}`, xp: reward, earned });
    if (earned) {
      xp += reward;
    }
  }

  return { streak: run, xp, level: levelFor(xp), topics, achievements: list };
}

/** The achievements that finishing the challenge of `date` unlocked. */
export function earnedBy(progress: Progress, date: string): Achievement[] {
  const attempts = { ...progress.attempts };
  delete attempts[date];
  const before = new Set(
    progression({ ...progress, attempts }, date)
      .achievements.filter((a) => a.earned)
      .map((a) => a.id),
  );
  return progression(progress, date).achievements.filter((a) => a.earned && !before.has(a.id));
}
