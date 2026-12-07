import { Component, inject, input, OnInit, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  adminChangeQuestionStatus,
  adminCreateQuestion,
  adminGetQuestion,
  adminUpdateQuestion,
  AdminQuestionDto,
  Api,
  QuestionStatus,
  QuestionType,
} from '@daily-trivia/shared';
import { DIFFICULTIES, label, Topics, validationMessages } from '../core/content';
import { AiReviewPanel } from '../review/ai-review';
import { MAX_EXPLANATION, MAX_PROMPT, QuestionForm, questionForm, resetOptions, toRequest } from './question-form';

/** Create or edit one question, and move it through review (PRD §11.2, §11.6). */
@Component({
  selector: 'adm-question-edit',
  imports: [ReactiveFormsModule, RouterLink, AiReviewPanel],
  template: `
    <p><a routerLink="/questions">← Questions</a></p>
    <h1>{{ question() ? 'Question #' + question()!.id : 'New question' }}</h1>

    @if (question(); as q) {
      <p class="meta">
        <span class="badge" [attr.data-status]="q.status">{{ label(q.status) }}</span>
        {{ label(q.origin) }}
        @if (q.attribution) {
          · {{ q.attribution }}
        }
        @if (q.scheduledFor) {
          · Daily on {{ q.scheduledFor }}
        }
        · Played {{ q.timesServed }} times
      </p>
      @if (q.aiReview; as review) {
        <adm-ai-review class="panel" [review]="review" [difficulty]="q.difficulty" [topicId]="q.topicId" />
      }
    }

    @if (loadError()) {
      <p class="error" role="alert">Couldn't load this question.</p>
    } @else {
      <form [formGroup]="form" (ngSubmit)="save()" class="card stack">
        <div class="row">
          <label>
            Topic
            <select formControlName="topicId">
              @for (topic of topics.all(); track topic.id) {
                <option [ngValue]="topic.id">{{ topic.name }}</option>
              }
            </select>
          </label>
          <label>
            Difficulty
            <select formControlName="difficulty">
              @for (d of difficulties; track d) {
                <option [ngValue]="d">{{ label(d) }}</option>
              }
            </select>
          </label>
          <label>
            Type
            <select formControlName="type" (change)="typeChanged($any($event.target).value)">
              <option value="multipleChoice">Multiple choice</option>
              <option value="trueFalse">True / false</option>
            </select>
          </label>
        </div>

        <label>
          Question
          <textarea formControlName="prompt" rows="2"></textarea>
          <span class="hint">{{ form.controls.prompt.value.length }} / {{ maxPrompt }} (140 or less reads best on a phone)</span>
        </label>

        <fieldset>
          <legend>Options: select the correct one</legend>
          @for (option of form.controls.options.controls; track $index) {
            <div class="option">
              <input
                type="radio"
                [id]="'correct-' + $index"
                [value]="$index"
                formControlName="correctIndex"
                [attr.aria-label]="'Option ' + ($index + 1) + ' is correct'"
              />
              <input
                type="text"
                [formControl]="option"
                [readOnly]="form.controls.type.value === 'trueFalse'"
                [attr.aria-label]="'Option ' + ($index + 1)"
              />
              @if (form.controls.correctIndex.value === $index) {
                <span class="badge ok">Correct</span>
              }
            </div>
          }
        </fieldset>

        <label>
          Explanation (shown after answering, required for approval)
          <textarea formControlName="explanation" rows="3"></textarea>
          <span class="hint">{{ form.controls.explanation.value.length }} / {{ maxExplanation }}</span>
        </label>

        <label>
          Source URL (required for AI questions)
          <input type="url" formControlName="sourceUrl" placeholder="https://" />
        </label>

        @if (messages().length > 0) {
          <ul class="error" role="alert">
            @for (m of messages(); track m) {
              <li>{{ m }}</li>
            }
          </ul>
        }
        @if (saved()) {
          <p class="ok" role="status">{{ saved() }}</p>
        }

        <div class="actions">
          <button type="submit" class="primary" [disabled]="busy()">Save</button>
          @if (question(); as q) {
            @if (q.status !== 'approved') {
              <button type="button" class="success" [disabled]="busy()" (click)="setStatus('approved')">Save and approve</button>
            }
            @if (q.status === 'draft') {
              <button type="button" [disabled]="busy()" (click)="setStatus('inReview')">Mark ready for review</button>
            }
            @if (q.status === 'approved') {
              <button type="button" [disabled]="busy()" (click)="setStatus('hidden')">Hide from players</button>
            }
            @if (q.status !== 'archived') {
              <button type="button" class="danger" [disabled]="busy()" (click)="setStatus('archived')">Archive</button>
            } @else {
              <button type="button" [disabled]="busy()" (click)="setStatus('draft')">Restore as draft</button>
            }
          }
        </div>
      </form>
    }
  `,
  styles: `
    .panel {
      display: block;
      margin-bottom: 16px;
    }
    .row {
      display: flex;
      gap: 16px;
    }
    .option {
      display: flex;
      align-items: center;
      gap: 8px;
      margin-bottom: 8px;
    }
    .option input[type='text'] {
      flex: 1;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
    }
  `,
})
export class QuestionEditPage implements OnInit {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly topics = inject(Topics);

  /** The question id from the route, or "new". */
  readonly id = input.required<string>();

  protected readonly difficulties = DIFFICULTIES;
  protected readonly label = label;
  protected readonly maxPrompt = MAX_PROMPT;
  protected readonly maxExplanation = MAX_EXPLANATION;

  protected readonly question = signal<AdminQuestionDto | null>(null);
  protected form: QuestionForm = questionForm();
  protected readonly busy = signal(false);
  protected readonly messages = signal<string[]>([]);
  protected readonly saved = signal('');
  protected readonly loadError = signal(false);

  ngOnInit(): void {
    void this.topics.load().catch(() => undefined);
    if (this.id() !== 'new') {
      void this.load(Number(this.id()));
    }
  }

  /** Reads the type from the event: the form control may not have seen the change yet. */
  protected typeChanged(type: QuestionType): void {
    resetOptions(this.form, type);
  }

  /** Saves the form; returns the saved question, or null when the server rejected it. */
  protected async save(): Promise<AdminQuestionDto | null> {
    this.busy.set(true);
    this.messages.set([]);
    this.saved.set('');
    try {
      const body = toRequest(this.form);
      const current = this.question();
      const result = current
        ? await this.api.invoke(adminUpdateQuestion, { id: current.id, body })
        : await this.api.invoke(adminCreateQuestion, { body });
      this.show(result);
      this.saved.set('Saved.');
      if (!current) {
        await this.router.navigate(['/questions', result.id], { replaceUrl: true });
      }
      return result;
    } catch (error) {
      this.messages.set(validationMessages(error));
      return null;
    } finally {
      this.busy.set(false);
    }
  }

  protected async setStatus(status: QuestionStatus): Promise<void> {
    const saved = await this.save();
    if (!saved) {
      return;
    }
    this.busy.set(true);
    try {
      this.show(await this.api.invoke(adminChangeQuestionStatus, { id: saved.id, body: { status } }));
      this.saved.set(`Saved and marked ${label(status).toLowerCase()}.`);
    } catch (error) {
      this.saved.set('');
      this.messages.set(validationMessages(error));
    } finally {
      this.busy.set(false);
    }
  }

  private async load(id: number): Promise<void> {
    try {
      this.show(await this.api.invoke(adminGetQuestion, { id }));
    } catch {
      this.loadError.set(true);
    }
  }

  private show(question: AdminQuestionDto): void {
    this.question.set(question);
    this.form = questionForm(question);
  }
}
