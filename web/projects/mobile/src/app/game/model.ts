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
}

export interface HiddenQuestion {
  id: number;
  prompt: string;
  answer: string;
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
}

export function emptyProgress(): Progress {
  return { version: 1, interests: [], attempts: {}, seen: {}, hidden: [] };
}
