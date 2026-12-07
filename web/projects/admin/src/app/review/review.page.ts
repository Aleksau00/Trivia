import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  adminChangeQuestionStatus,
  adminGetQuestion,
  adminListQuestions,
  adminUpdateQuestion,
  AdminQuestionDto,
  Api,
  QuestionStatus,
} from '@daily-trivia/shared';
import { label, Topics, validationMessages } from '../core/content';
import { MAX_EXPLANATION } from '../questions/question-form';

const BATCH = 50;

/**
 * The review queue (PRD §11.2, §11.6): drafts and questions in review, oldest first, one at a time.
 * Shortcuts: A approve, R reject (archive), S or → skip, E open the full editor, Ctrl+Enter approve from a text box.
 */
@Component({
  selector: 'adm-review',
  imports: [FormsModule],
  host: { '(document:keydown)': 'onKey($event)' },
  template: `
    <h1>Review queue</h1>

    @if (loadError()) {
      <p class="error" role="alert">Couldn't load the queue. Is the API running?</p>
    } @else if (loading()) {
      <p>Loading…</p>
    } @else if (current(); as q) {
      <p class="hint">
        {{ remaining() }} waiting · {{ skipped().size }} skipped · Keys: <kbd>A</kbd> approve, <kbd>R</kbd> reject,
        <kbd>S</kbd> skip, <kbd>E</kbd> edit
      </p>

      <article class="card stack" aria-live="polite">
        <p class="meta">
          #{{ q.id }} · {{ topics.name(q.topicId) }} · {{ label(q.difficulty) }} · {{ label(q.type) }} ·
          <span class="badge" [attr.data-status]="q.status">{{ label(q.status) }}</span> · {{ label(q.origin) }}
        </p>
        <h2 class="prompt">{{ q.prompt }}</h2>

        <ol class="options">
          @for (option of q.options; track option.id) {
            <li [class.correct]="option.isCorrect">
              {{ option.text }}
              @if (option.isCorrect) {
                <span class="badge ok">✓ Correct</span>
              }
            </li>
          }
        </ol>

        <label>
          Explanation (required to approve)
          <textarea name="explanation" rows="3" [(ngModel)]="explanation" (keydown)="onFieldKey($event)"></textarea>
          <span class="hint">{{ explanation.length }} / {{ maxExplanation }}</span>
        </label>
        <label>
          Source URL
          <input type="url" name="sourceUrl" placeholder="https://" [(ngModel)]="sourceUrl" (keydown)="onFieldKey($event)" />
        </label>

        @if (messages().length > 0) {
          <ul class="error" role="alert">
            @for (m of messages(); track m) {
              <li>{{ m }}</li>
            }
          </ul>
        }

        <div class="actions">
          <button type="button" class="success" [disabled]="busy()" (click)="approve()">Approve (A)</button>
          <button type="button" class="danger" [disabled]="busy()" (click)="decide('archived')">Reject (R)</button>
          <button type="button" [disabled]="busy()" (click)="skip()">Skip (S)</button>
          <button type="button" [disabled]="busy()" (click)="edit()">Edit (E)</button>
        </div>
      </article>
    } @else {
      <p class="card">
        Nothing left to review.
        @if (skipped().size > 0) {
          <button type="button" class="link" (click)="resetSkipped()">Show the {{ skipped().size }} skipped again</button>
        }
      </p>
    }
  `,
  styles: `
    .prompt {
      font-size: 1.25rem;
      margin: 0;
    }
    .options {
      margin: 0;
      padding-left: 24px;
    }
    .options li {
      padding: 6px 0;
    }
    .options li.correct {
      font-weight: 600;
    }
    .actions {
      display: flex;
      gap: 8px;
    }
    kbd {
      border: 1px solid #c9ccd6;
      border-radius: 4px;
      padding: 0 4px;
      font-size: 0.85em;
    }
  `,
})
export class ReviewPage {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly topics = inject(Topics);

  protected readonly label = label;
  protected readonly maxExplanation = MAX_EXPLANATION;

  private readonly queue = signal<number[]>([]);
  protected readonly skipped = signal<ReadonlySet<number>>(new Set());
  protected readonly current = signal<AdminQuestionDto | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly busy = signal(false);
  protected readonly messages = signal<string[]>([]);
  protected readonly remaining = computed(() => this.queue().filter((id) => !this.skipped().has(id)).length);

  protected explanation = '';
  protected sourceUrl = '';

  constructor() {
    void this.topics.load().catch(() => undefined);
    void this.next();
  }

  protected onKey(event: KeyboardEvent): void {
    const target = event.target;
    const typing = target instanceof Element && target.closest('input, textarea, select') !== null;
    if (typing || event.ctrlKey || event.metaKey || event.altKey || this.busy() || !this.current()) {
      return;
    }
    switch (event.key.toLowerCase()) {
      case 'a':
        event.preventDefault();
        void this.approve();
        break;
      case 'r':
        event.preventDefault();
        void this.decide('archived');
        break;
      case 's':
      case 'arrowright':
        event.preventDefault();
        void this.skip();
        break;
      case 'e':
        event.preventDefault();
        void this.edit();
        break;
    }
  }

  /** Ctrl+Enter approves from the explanation or source box. */
  protected onFieldKey(event: KeyboardEvent): void {
    if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) {
      event.preventDefault();
      void this.approve();
    }
  }

  /** Saves the edited explanation and source, then approves. */
  protected async approve(): Promise<void> {
    const q = this.current();
    if (!q || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.messages.set([]);
    try {
      if (q.explanation !== this.explanation || (q.sourceUrl ?? '') !== this.sourceUrl) {
        await this.api.invoke(adminUpdateQuestion, {
          id: q.id,
          body: {
            topicId: q.topicId,
            type: q.type,
            difficulty: q.difficulty,
            prompt: q.prompt,
            explanation: this.explanation,
            sourceUrl: this.sourceUrl.trim() || null,
            options: q.options.map((o) => ({ text: o.text, isCorrect: o.isCorrect })),
          },
        });
      }
      await this.api.invoke(adminChangeQuestionStatus, { id: q.id, body: { status: 'approved' } });
      await this.done(q.id);
    } catch (error) {
      this.messages.set(validationMessages(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async decide(status: QuestionStatus): Promise<void> {
    const q = this.current();
    if (!q || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.messages.set([]);
    try {
      await this.api.invoke(adminChangeQuestionStatus, { id: q.id, body: { status } });
      await this.done(q.id);
    } catch (error) {
      this.messages.set(validationMessages(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async skip(): Promise<void> {
    const q = this.current();
    if (q) {
      this.skipped.update((s) => new Set(s).add(q.id));
      await this.next();
    }
  }

  protected async edit(): Promise<void> {
    const q = this.current();
    if (q) {
      await this.router.navigate(['/questions', q.id]);
    }
  }

  protected async resetSkipped(): Promise<void> {
    this.skipped.set(new Set());
    this.queue.set([]);
    await this.next();
  }

  private async done(id: number): Promise<void> {
    this.queue.update((ids) => ids.filter((x) => x !== id));
    await this.next();
  }

  /** Shows the oldest question not skipped, refilling the queue from the API when it runs dry. */
  private async next(): Promise<void> {
    try {
      let id = this.nextId();
      if (id === undefined) {
        await this.refill();
        id = this.nextId();
      }
      if (id === undefined) {
        this.show(null);
      } else {
        this.show(await this.api.invoke(adminGetQuestion, { id }));
      }
      this.loadError.set(false);
    } catch {
      this.loadError.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private nextId(): number | undefined {
    return this.queue().find((id) => !this.skipped().has(id));
  }

  private async refill(): Promise<void> {
    // Skipped questions stay in their status, so fetch enough to see past them.
    const page = await this.api.invoke(adminListQuestions, {
      status: ['draft', 'inReview'],
      sort: 'oldest',
      page: 1,
      pageSize: Math.min(100, BATCH + this.skipped().size),
    });
    this.queue.set(page.items.map((q) => q.id));
  }

  private show(question: AdminQuestionDto | null): void {
    this.explanation = question?.explanation ?? '';
    this.sourceUrl = question?.sourceUrl ?? '';
    this.messages.set([]);
    this.current.set(question);
  }
}
