import { GAME_CONFIG } from './game-config';

export type Difficulty = 'easy' | 'medium' | 'hard';

export interface Topic {
  id: number;
  slug: string;
  name: string;
  accentColor: string;
}

/** A question as it ships in `content/questions.json`, written by the content tool's `export` command. */
export interface Question {
  id: number;
  topicId: number;
  difficulty: Difficulty;
  type: 'multipleChoice' | 'trueFalse';
  prompt: string;
  options: string[];
  /** Index of the right answer in `options`. */
  correct: number;
  /** May be empty. */
  explanation: string;
}

export interface QuestionBank {
  version: number;
  attribution: string;
  topics: Topic[];
  questions: Question[];
}

/**
 * One position in a day's challenge. It keeps its own copy of the question, so past results stay readable
 * after an update changes or drops the question.
 */
export interface Slot {
  questionId: number;
  topicId: number;
  difficulty: Difficulty;
  prompt: string;
  /** In the order they are shown. */
  options: string[];
  correct: number;
  explanation: string;
  /** When the question first appeared (ms since 1970), which is when its timer started. */
  shownAt: number | null;
  answer: Answer | null;
}

export interface Answer {
  /** The option picked, or null when time ran out. */
  choice: number | null;
  isCorrect: boolean;
  timedOut: boolean;
  elapsedMs: number;
  points: number;
}

export type AttemptStatus = 'inProgress' | 'completed' | 'incomplete';

/** The one attempt at one date's Daily Challenge (PRD FR-D3). */
export interface Attempt {
  date: string;
  status: AttemptStatus;
  slots: Slot[];
  /** True when this challenge was started with the extended-time option on. */
  extendedTime?: boolean;
}

export interface HiddenQuestion {
  id: number;
  prompt: string;
  answer: string;
}

/** A question in a practice round. Practice is untimed, so all there is to keep is the option picked. */
export interface PracticeSlot extends Omit<Slot, 'shownAt' | 'answer'> {
  /** True when it is here because the player got it wrong before. */
  isReview: boolean;
  /** The option picked, or null while unanswered. */
  choice: number | null;
}

/** An untimed round (PRD FR-P1). */
export interface PracticeRound {
  /** The topic it was started for, or null for "My mix". */
  topicId: number | null;
  slots: PracticeSlot[];
}

/** A question the player got wrong and hasn't learned yet (PRD §5.4). */
export interface ReviewItem {
  /** Which of the review intervals it is waiting out, starting at 0. */
  step: number;
  /** The first date it can come back, yyyy-MM-dd. */
  due: string;
}

/**
 * Everything the app saves on the phone. A newer app version must be able to read what an older one saved
 * (PRD §13.3): change the shape only by adding to it, or by raising `version` and converting.
 */
export interface Progress {
  version: 1;
  interests: number[];
  /** Keyed by local date, yyyy-MM-dd. */
  attempts: Record<string, Attempt>;
  /** Question id to the date it was last shown. */
  seen: Record<string, string>;
  hidden: HiddenQuestion[];
  /** Mistakes waiting for review, by question id. */
  review: Record<string, ReviewItem>;
  /** How many mistakes have made it through every review interval. */
  learnedCount: number;
  /** The latest practice round, finished or not. */
  practiceRound: PracticeRound | null;
  practiceRoundsCompleted: number;
  practiceXp: number;
  /** Sound effects and vibration. */
  soundsOn: boolean;
  reminder: ReminderSettings;
  /** Practice answers by date and then topic id, for stats and mastery. */
  practiceLog: Record<string, Record<string, Tally>>;
  extendedTime: boolean;
  reduceMotion: boolean;
  /** The language picked in Profile, or null to follow the phone (PRD FR-L1). */
  language: 'en' | 'sr' | null;
}

export interface Tally {
  answered: number;
  correct: number;
  mastery: number;
}

/** The daily reminder (PRD §10). */
export interface ReminderSettings {
  enabled: boolean;
  /** HH:mm, local time. */
  time: string;
  /** True once the player has been offered the reminder, so it isn't offered again (FR-N4). */
  offered: boolean;
}

export function emptyProgress(): Progress {
  return {
    version: 1,
    interests: [],
    attempts: {},
    seen: {},
    hidden: [],
    review: {},
    learnedCount: 0,
    practiceRound: null,
    practiceRoundsCompleted: 0,
    practiceXp: 0,
    soundsOn: true,
    practiceLog: {},
    extendedTime: false,
    reduceMotion: false,
    language: null,
    reminder: { enabled: false, time: GAME_CONFIG.notifications.reminderDefault, offered: false },
  };
}
