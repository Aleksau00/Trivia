import { inject, Injectable, signal } from '@angular/core';
import {
  closeStale,
  composeDaily,
  correctCount,
  currentSlotIndex,
  expireOverdue,
  localDate,
  maxScore,
  recordAnswer,
  score,
  timeLimitMs,
} from './daily-engine';
import { GAME_CONFIG } from './game-config';
import {
  Attempt,
  AttemptStatus,
  Difficulty,
  emptyProgress,
  HiddenQuestion,
  PracticeSlot,
  Progress,
  Question,
  ReminderSettings,
  Topic,
} from './model';
import {
  addDays,
  answerPractice,
  composePractice,
  currentPracticeIndex,
  dueReviews,
  recordReview,
  reviewFromAttempts,
  roundXp,
} from './practice-engine';
import { Language, language, phoneLanguage } from '../core/i18n';
import { serbianPool } from './localize';
import { PROGRESS_STORE } from './progress-store';
import { Achievement, dailyXp, earnedBy, Progression, progression, streak } from './progression';
import { QUESTION_BANK, TRANSLATIONS, Translations } from './question-bank';

export interface TodaySummary {
  date: string;
  status: AttemptStatus | 'notStarted';
  answeredCount: number;
  questionCount: number;
  score: number;
  correctCount: number;
  maxScore: number;
  streak: number;
  freezes: number;
  /** How each question went, in order. */
  marks: ('right' | 'wrong' | 'open')[];
}

export interface QuestionView {
  date: string;
  slotIndex: number;
  questionCount: number;
  topicId: number;
  difficulty: Difficulty;
  prompt: string;
  options: string[];
  timeLimitMs: number;
  remainingMs: number;
}

export type NextQuestion =
  { kind: 'question'; question: QuestionView } | { kind: 'notStarted' } | { kind: 'finished' };

export interface AnswerResult {
  isCorrect: boolean;
  timedOut: boolean;
  chosenOptionIndex: number | null;
  correctOptionIndex: number;
  points: number;
  explanation: string;
  score: number;
  attemptFinished: boolean;
}

export interface ResultSlot {
  slotIndex: number;
  topicId: number;
  difficulty: Difficulty;
  prompt: string;
  correctAnswer: string;
  answered: boolean;
  isCorrect: boolean;
  timedOut: boolean;
  elapsedMs: number | null;
  points: number;
}

export interface DailyResult {
  date: string;
  status: AttemptStatus;
  score: number;
  maxScore: number;
  correctCount: number;
  questionCount: number;
  totalElapsedMs: number;
  slots: ResultSlot[];
  /** The streak as it stood at the end of that day. */
  streak: number;
  /** True when that day set a new longest streak. */
  streakRecord: boolean;
  xp: number;
  /** Achievements that day's challenge unlocked. */
  achievements: Achievement[];
}

export interface DailyScore {
  date: string;
  score: number;
}

export interface Overview extends Progression {
  today: string;
  /** Finished dailies of the last 30 days, oldest first. */
  history: DailyScore[];
  played: number;
  averageScore: number;
  bestScore: number;
  perfectDays: number;
  answered: number;
  correct: number;
}

export interface PracticeSummary {
  /** Mistakes ready to come back, across your topics. */
  dueCount: number;
  dueByTopic: Record<number, number>;
  /** A round left unfinished, if there is one. */
  unfinished: { topicId: number | null; answeredCount: number; questionCount: number } | null;
}

export interface PracticeQuestionView {
  slotIndex: number;
  questionCount: number;
  topicId: number;
  difficulty: Difficulty;
  prompt: string;
  options: string[];
  isReview: boolean;
}

export interface PracticeResultSlot {
  topicId: number;
  difficulty: Difficulty;
  prompt: string;
  correctAnswer: string;
  isCorrect: boolean;
}

export interface PracticeResult {
  topicId: number | null;
  correctCount: number;
  questionCount: number;
  xp: number;
  slots: PracticeResultSlot[];
}

export type NextPracticeQuestion =
  | { kind: 'question'; question: PracticeQuestionView }
  | { kind: 'finished'; result: PracticeResult }
  | { kind: 'notStarted' };

export interface PracticeAnswerResult {
  isCorrect: boolean;
  chosenOptionIndex: number;
  correctOptionIndex: number;
  explanation: string;
  roundFinished: boolean;
}

/**
 * The game on the phone: holds the bundled questions and the saved progress, applies the rules in
 * `daily-engine.ts` and `practice-engine.ts` and saves every change.
 */
@Injectable({ providedIn: 'root' })
export class GameService {
  private readonly loadQuestions = inject(QUESTION_BANK);
  private readonly loadTranslations = inject(TRANSLATIONS);
  private readonly store = inject(PROGRESS_STORE);

  private questions: Question[] = [];
  private translations: Translations = {};
  private progress: Progress = emptyProgress();
  private loading: Promise<void> | null = null;

  readonly topics = signal<readonly Topic[]>([]);
  readonly interests = signal<readonly number[]>([]);
  readonly hidden = signal<readonly HiddenQuestion[]>([]);
  readonly attribution = signal('');
  readonly soundsOn = signal(true);
  readonly extendedTime = signal(false);
  readonly reduceMotion = signal(false);
  readonly reminder = signal<ReminderSettings>(emptyProgress().reminder);

  /** Loads the questions and progress once. A failed load can be retried. */
  ready(): Promise<void> {
    this.loading ??= this.load().catch((error: unknown) => {
      this.loading = null;
      throw error;
    });
    return this.loading;
  }

  topic(id: number): Topic | undefined {
    return this.topics().find((t) => t.id === id);
  }

  async saveInterests(topicIds: readonly number[]): Promise<void> {
    await this.ready();
    this.progress.interests = [...topicIds].sort((a, b) => a - b);
    // An open practice round must not go on to ask about a topic that was just dropped (FR-T3).
    if (this.progress.practiceRound?.slots.some((slot) => !topicIds.includes(slot.topicId))) {
      this.progress.practiceRound = null;
    }
    this.interests.set(this.progress.interests);
    await this.save();
  }

  async setSounds(on: boolean): Promise<void> {
    await this.ready();
    this.progress.soundsOn = on;
    this.soundsOn.set(on);
    await this.save();
  }

  async setReminder(change: Partial<ReminderSettings>): Promise<void> {
    await this.ready();
    this.progress.reminder = { ...this.progress.reminder, ...change };
    this.reminder.set(this.progress.reminder);
    await this.save();
  }

  /** Everything the progress screen shows (PRD §6.3). */
  async overview(): Promise<Overview> {
    await this.ready();
    const today = localDate();
    await this.current(today);
    const all = progression(this.progress, today);
    const done = Object.values(this.progress.attempts)
      .filter((a) => a.status === 'completed')
      .sort((a, b) => a.date.localeCompare(b.date));
    const scores = done.map(score);
    const since = addDays(today, 1 - GAME_CONFIG.stats.recentDays);
    const topics = [...all.topics.values()];
    return {
      ...all,
      today,
      history: done.filter((a) => a.date >= since).map((a) => ({ date: a.date, score: score(a) })),
      played: done.length,
      averageScore: scores.length
        ? Math.round(scores.reduce((a, b) => a + b, 0) / scores.length)
        : 0,
      bestScore: Math.max(0, ...scores),
      perfectDays: done.filter((a) => correctCount(a) === a.slots.length).length,
      answered: topics.reduce((sum, t) => sum + t.answered, 0),
      correct: topics.reduce((sum, t) => sum + t.correct, 0),
    };
  }

  async setLanguage(value: Language): Promise<void> {
    await this.ready();
    this.progress.language = value;
    language.set(value);
    await this.save();
  }

  /** The questions in the current language. Saved slots keep the text they were played in (FR-L5). */
  private pool(): Question[] {
    return language() === 'sr'
      ? serbianPool(this.questions, this.translations, this.progress.seen)
      : this.questions;
  }

  async setExtendedTime(on: boolean): Promise<void> {
    await this.ready();
    this.progress.extendedTime = on;
    this.extendedTime.set(on);
    await this.save();
  }

  async setReduceMotion(on: boolean): Promise<void> {
    await this.ready();
    this.progress.reduceMotion = on;
    this.reduceMotion.set(on);
    await this.save();
  }

  /** All saved progress as text, for a backup file. */
  async backup(): Promise<string> {
    await this.ready();
    return JSON.stringify(this.progress);
  }

  /** Replaces all progress with a backup's. Returns false, changing nothing, if it isn't one. */
  async restore(text: string): Promise<boolean> {
    await this.ready();
    let data: Partial<Progress>;
    try {
      data = JSON.parse(text) as Partial<Progress>;
    } catch {
      return false;
    }
    if (
      data?.version !== 1 ||
      !Array.isArray(data.interests) ||
      typeof data.attempts !== 'object'
    ) {
      return false;
    }
    // What was there is kept aside, in case the wrong file was picked.
    await this.store.setAside(JSON.stringify(this.progress));
    this.progress = await this.read(text);
    this.publish();
    await this.save();
    return true;
  }

  async today(): Promise<TodaySummary> {
    await this.ready();
    const date = localDate();
    const attempt = await this.current(date);
    return {
      date,
      status: attempt?.status ?? 'notStarted',
      answeredCount: attempt?.slots.filter((s) => s.answer !== null).length ?? 0,
      questionCount: GAME_CONFIG.daily.slots.length,
      score: attempt ? score(attempt) : 0,
      correctCount: attempt ? correctCount(attempt) : 0,
      maxScore: maxScore(),
      ...this.streakToday(date),
      marks: GAME_CONFIG.daily.slots.map((_, i) => {
        const answer = attempt?.slots[i]?.answer;
        return answer ? (answer.isCorrect ? 'right' : 'wrong') : 'open';
      }),
    };
  }

  /** Composes today's challenge, unless it already exists (PRD FR-D2, FR-D3). */
  async start(): Promise<void> {
    await this.ready();
    const date = localDate();
    if (!this.progress.attempts[date]) {
      this.progress.attempts[date] = composeDaily(this.pool(), this.progress, date, Math.random);
      this.progress.attempts[date].extendedTime = this.progress.extendedTime;
      await this.save();
    }
  }

  /** The question to show now. Showing it for the first time starts its timer (PRD FR-D5). */
  async nextQuestion(): Promise<NextQuestion> {
    await this.ready();
    const date = localDate();
    const attempt = await this.current(date);
    if (!attempt) {
      return { kind: 'notStarted' };
    }
    if (attempt.status !== 'inProgress') {
      return { kind: 'finished' };
    }

    const slotIndex = currentSlotIndex(attempt);
    const slot = attempt.slots[slotIndex];
    const now = Date.now();
    if (slot.shownAt === null) {
      slot.shownAt = now;
      this.progress.seen[slot.questionId] = date;
      await this.save();
    }

    return {
      kind: 'question',
      question: {
        date,
        slotIndex,
        questionCount: attempt.slots.length,
        topicId: slot.topicId,
        difficulty: slot.difficulty,
        prompt: slot.prompt,
        options: slot.options,
        timeLimitMs: timeLimitMs(attempt),
        remainingMs: Math.max(0, timeLimitMs(attempt) - (now - slot.shownAt)),
      },
    };
  }

  /** Answers a question that is on screen; `choice` null means time ran out. */
  async answer(date: string, slotIndex: number, choice: number | null): Promise<AnswerResult> {
    await this.ready();
    const attempt = this.progress.attempts[date];
    if (!attempt) {
      throw new Error('There is no challenge on this date.');
    }
    if (recordAnswer(attempt, slotIndex, choice, Date.now())) {
      const { questionId, answer } = attempt.slots[slotIndex];
      recordReview(this.progress, questionId, answer!.isCorrect, attempt.date);
      await this.save();
    }

    const slot = attempt.slots[slotIndex];
    if (!slot.answer) {
      throw new Error('This question is not open.');
    }
    return {
      isCorrect: slot.answer.isCorrect,
      timedOut: slot.answer.timedOut,
      chosenOptionIndex: slot.answer.choice,
      correctOptionIndex: slot.correct,
      points: slot.answer.points,
      explanation: slot.explanation,
      score: score(attempt),
      attemptFinished: attempt.status !== 'inProgress',
    };
  }

  /** The results for a date, or null when it wasn't played or is still going (PRD FR-D8). */
  async result(date: string): Promise<DailyResult | null> {
    await this.ready();
    await this.current(localDate());
    const attempt = this.progress.attempts[date];
    if (!attempt || attempt.status === 'inProgress') {
      return null;
    }

    const run = streak(this.progress.attempts, date);
    const earlier = streak(this.progress.attempts, addDays(date, -1));
    return {
      date,
      streak: run.current,
      streakRecord: run.current > 1 && run.longest > earlier.longest,
      xp: dailyXp(attempt),
      achievements: earnedBy(this.progress, date),
      status: attempt.status,
      score: score(attempt),
      maxScore: maxScore(),
      correctCount: correctCount(attempt),
      questionCount: attempt.slots.length,
      totalElapsedMs: attempt.slots.reduce((sum, s) => sum + (s.answer?.elapsedMs ?? 0), 0),
      slots: attempt.slots.map((s, slotIndex) => ({
        slotIndex,
        topicId: s.topicId,
        difficulty: s.difficulty,
        prompt: s.prompt,
        correctAnswer: s.options[s.correct],
        answered: s.answer !== null,
        isCorrect: s.answer?.isCorrect ?? false,
        timedOut: s.answer?.timedOut ?? false,
        elapsedMs: s.answer?.elapsedMs ?? null,
        points: s.answer?.points ?? 0,
      })),
    };
  }

  /** "This question is wrong": it never comes back (PRD FR-R1). */
  async hide(date: string, slotIndex: number): Promise<void> {
    await this.ready();
    await this.hideQuestion(this.progress.attempts[date]?.slots[slotIndex]);
  }

  /** What the Practice tab shows (PRD §12.1). */
  async practiceSummary(): Promise<PracticeSummary> {
    await this.ready();
    const date = localDate();
    await this.current(date);
    const due = dueReviews(this.pool(), this.progress, date);
    const dueByTopic: Record<number, number> = {};
    for (const question of due) {
      dueByTopic[question.topicId] = (dueByTopic[question.topicId] ?? 0) + 1;
    }
    const round = this.progress.practiceRound;
    const answeredCount = round?.slots.filter((s) => s.choice !== null).length ?? 0;
    return {
      dueCount: due.length,
      dueByTopic,
      unfinished:
        round && answeredCount < round.slots.length
          ? { topicId: round.topicId, answeredCount, questionCount: round.slots.length }
          : null,
    };
  }

  /** Starts a new round for one topic, or "My mix" when `topicId` is null, replacing any earlier one (FR-P1). */
  async startPractice(topicId: number | null): Promise<void> {
    await this.ready();
    const date = localDate();
    await this.current(date);
    this.progress.practiceRound = composePractice(
      this.pool(),
      this.progress,
      topicId,
      date,
      Math.random,
    );
    await this.save();
  }

  /** The practice question to show now, or the round's result once all are answered. */
  async nextPracticeQuestion(): Promise<NextPracticeQuestion> {
    await this.ready();
    const round = this.progress.practiceRound;
    if (!round) {
      return { kind: 'notStarted' };
    }
    const slotIndex = currentPracticeIndex(round);
    if (slotIndex === -1) {
      return {
        kind: 'finished',
        result: {
          topicId: round.topicId,
          correctCount: round.slots.filter((s) => s.choice === s.correct).length,
          questionCount: round.slots.length,
          xp: roundXp(round),
          slots: round.slots.map((s) => ({
            topicId: s.topicId,
            difficulty: s.difficulty,
            prompt: s.prompt,
            correctAnswer: s.options[s.correct],
            isCorrect: s.choice === s.correct,
          })),
        },
      };
    }

    const slot = round.slots[slotIndex];
    const date = localDate();
    if (this.progress.seen[slot.questionId] !== date) {
      this.progress.seen[slot.questionId] = date;
      await this.save();
    }
    return {
      kind: 'question',
      question: {
        slotIndex,
        questionCount: round.slots.length,
        topicId: slot.topicId,
        difficulty: slot.difficulty,
        prompt: slot.prompt,
        options: slot.options,
        isReview: slot.isReview,
      },
    };
  }

  /** Answers the practice question on screen. */
  async answerPractice(slotIndex: number, choice: number): Promise<PracticeAnswerResult> {
    await this.ready();
    if (answerPractice(this.progress, slotIndex, choice, localDate())) {
      await this.save();
    }

    const round = this.progress.practiceRound;
    const slot = round?.slots[slotIndex];
    if (!round || !slot || slot.choice === null) {
      throw new Error('This question is not open.');
    }
    return {
      isCorrect: slot.choice === slot.correct,
      chosenOptionIndex: slot.choice,
      correctOptionIndex: slot.correct,
      explanation: slot.explanation,
      roundFinished: currentPracticeIndex(round) === -1,
    };
  }

  /** "This question is wrong" during practice (PRD FR-P5). */
  async hidePractice(slotIndex: number): Promise<void> {
    await this.ready();
    await this.hideQuestion(this.progress.practiceRound?.slots[slotIndex]);
  }

  private async hideQuestion(
    slot: Pick<PracticeSlot, 'questionId' | 'prompt' | 'options' | 'correct'> | undefined,
  ): Promise<void> {
    if (!slot || this.progress.hidden.some((h) => h.id === slot.questionId)) {
      return;
    }
    this.progress.hidden = [
      ...this.progress.hidden,
      { id: slot.questionId, prompt: slot.prompt, answer: slot.options[slot.correct] },
    ];
    delete this.progress.review[slot.questionId];
    this.hidden.set(this.progress.hidden);
    await this.save();
  }

  /** Today's attempt, after closing earlier days and any question whose time ran out. */
  private async current(date: string): Promise<Attempt | undefined> {
    const closed = closeStale(this.progress, date);
    const attempt = this.progress.attempts[date];
    const open = attempt ? currentSlotIndex(attempt) : -1;
    const expired = attempt ? expireOverdue(attempt, Date.now()) : false;
    if (attempt && expired) {
      recordReview(this.progress, attempt.slots[open].questionId, false, attempt.date);
    }
    if (closed || expired) {
      await this.save();
    }
    return attempt;
  }

  private async load(): Promise<void> {
    const [bank, saved, translations] = await Promise.all([
      this.loadQuestions(),
      this.store.load(),
      // Without them the game still works, in English.
      this.loadTranslations().catch(() => ({})),
    ]);
    this.translations = translations;
    this.questions = bank.questions;
    this.progress = await this.read(saved);
    this.topics.set(bank.topics);
    this.attribution.set(bank.attribution);
    this.publish();
  }

  private streakToday(date: string): { streak: number; freezes: number } {
    const { current, freezes } = streak(this.progress.attempts, date);
    return { streak: current, freezes };
  }

  /** Pushes the saved settings to the screens. */
  private publish(): void {
    language.set(this.progress.language ?? phoneLanguage());
    this.extendedTime.set(this.progress.extendedTime);
    this.reduceMotion.set(this.progress.reduceMotion);
    this.interests.set(this.progress.interests);
    this.hidden.set(this.progress.hidden);
    this.soundsOn.set(this.progress.soundsOn);
    this.reminder.set(this.progress.reminder);
  }

  private async read(saved: string | null): Promise<Progress> {
    if (saved === null) {
      return emptyProgress();
    }
    try {
      const progress = JSON.parse(saved) as Progress;
      if (progress.version === 1) {
        const merged = { ...emptyProgress(), ...progress };
        // Saved before mistake review existed: the wrong answers in past dailies become its first items.
        if (!('review' in progress)) {
          merged.review = reviewFromAttempts(merged);
        }
        return merged;
      }
    } catch {
      // Not JSON: handled below.
    }
    await this.store.setAside(saved);
    return emptyProgress();
  }

  private save(): Promise<void> {
    return this.store.save(JSON.stringify(this.progress));
  }
}
