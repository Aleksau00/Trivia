import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import {
  Api,
  ContentOrigin,
  Difficulty,
  getTopics,
  QuestionStatus,
  QuestionType,
  TopicDto,
} from '@daily-trivia/shared';

export const DIFFICULTIES: Difficulty[] = ['easy', 'medium', 'hard'];
export const STATUSES: QuestionStatus[] = ['draft', 'inReview', 'approved', 'hidden', 'archived'];
export const ORIGINS: ContentOrigin[] = ['manual', 'openTdb', 'ai'];

const LABELS: Record<string, string> = {
  easy: 'Easy',
  medium: 'Medium',
  hard: 'Hard',
  draft: 'Draft',
  inReview: 'In review',
  approved: 'Approved',
  hidden: 'Hidden',
  archived: 'Archived',
  manual: 'Manual',
  openTdb: 'Open Trivia DB',
  ai: 'AI',
  multipleChoice: 'Multiple choice',
  trueFalse: 'True / false',
  ambiguous: 'Ambiguous',
  timeSensitive: 'Time-sensitive',
  culturallyNarrow: 'Culturally narrow',
  unsuitableFor13Plus: 'Not for 13+',
};

export function label(value: Difficulty | QuestionStatus | ContentOrigin | QuestionType | string): string {
  return LABELS[value] ?? value;
}

/** Field errors from a validation problem response, flattened for display. */
export function validationMessages(error: unknown): string[] {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    const body = error.error as { errors?: Record<string, string[]>; title?: string };
    if (body.errors) {
      return Object.values(body.errors).flat();
    }
    if (body.title) {
      return [body.title];
    }
  }
  return ['Something went wrong. Is the API running?'];
}

/** The topic catalog, loaded once. */
@Injectable({ providedIn: 'root' })
export class Topics {
  private readonly api = inject(Api);
  readonly all = signal<TopicDto[]>([]);

  async load(): Promise<TopicDto[]> {
    if (this.all().length === 0) {
      this.all.set(await this.api.invoke(getTopics));
    }
    return this.all();
  }

  /** A question's topic name; null while it waits for a topic (ADR 0003). */
  name(id: number | null): string {
    if (id === null) {
      return 'No topic yet';
    }
    return this.all().find((t) => t.id === id)?.name ?? `Topic ${id}`;
  }
}
