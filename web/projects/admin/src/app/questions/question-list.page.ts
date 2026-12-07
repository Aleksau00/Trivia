import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  adminListQuestions,
  AdminListQuestions$Params,
  Api,
  ContentOrigin,
  Difficulty,
  QuestionPageDto,
  QuestionStatus,
} from '@daily-trivia/shared';
import { DIFFICULTIES, label, ORIGINS, STATUSES, Topics } from '../core/content';

/** The question bank (PRD §11.6): filter by topic, difficulty, status, origin and text. */
@Component({
  selector: 'adm-question-list',
  imports: [FormsModule, RouterLink],
  template: `
    <div class="heading">
      <h1>Questions</h1>
      <a class="button primary" routerLink="/questions/new">New question</a>
    </div>

    <form class="filters" (ngSubmit)="search(1)">
      <label>
        Topic
        <select name="topic" [(ngModel)]="topicId" (change)="search(1)">
          <option [ngValue]="null">All</option>
          @for (topic of topics.all(); track topic.id) {
            <option [ngValue]="topic.id">{{ topic.name }}</option>
          }
          <option ngValue="unassigned">No topic yet</option>
        </select>
      </label>
      <label>
        Difficulty
        <select name="difficulty" [(ngModel)]="difficulty" (change)="search(1)">
          <option [ngValue]="null">All</option>
          @for (d of difficulties; track d) {
            <option [ngValue]="d">{{ label(d) }}</option>
          }
        </select>
      </label>
      <label>
        Status
        <select name="status" [(ngModel)]="status" (change)="search(1)">
          <option [ngValue]="null">All</option>
          @for (s of statuses; track s) {
            <option [ngValue]="s">{{ label(s) }}</option>
          }
        </select>
      </label>
      <label>
        Origin
        <select name="origin" [(ngModel)]="origin" (change)="search(1)">
          <option [ngValue]="null">All</option>
          @for (o of origins; track o) {
            <option [ngValue]="o">{{ label(o) }}</option>
          }
        </select>
      </label>
      <label class="grow">
        Text
        <input type="search" name="text" placeholder="Search question text" [(ngModel)]="text" />
      </label>
      <button type="submit">Search</button>
    </form>

    @if (error()) {
      <p class="error" role="alert">Couldn't load questions. Is the API running?</p>
    } @else if (page(); as p) {
      <p class="hint">{{ p.total }} questions</p>
      <table>
        <thead>
          <tr>
            <th scope="col">Question</th>
            <th scope="col">Topic</th>
            <th scope="col">Difficulty</th>
            <th scope="col">Status</th>
            <th scope="col">Origin</th>
            <th scope="col">Explanation</th>
          </tr>
        </thead>
        <tbody>
          @for (q of p.items; track q.id) {
            <tr>
              <td>
                <a [routerLink]="['/questions', q.id]">{{ q.prompt }}</a>
                @if (q.type === 'trueFalse') {
                  <span class="badge">True / false</span>
                }
              </td>
              <td>{{ topics.name(q.topicId) }}</td>
              <td>{{ label(q.difficulty) }}</td>
              <td><span class="badge" [attr.data-status]="q.status">{{ label(q.status) }}</span></td>
              <td>{{ label(q.origin) }}</td>
              <td>{{ q.hasExplanation ? 'Yes' : 'Missing' }}</td>
            </tr>
          } @empty {
            <tr>
              <td colspan="6">No questions match.</td>
            </tr>
          }
        </tbody>
      </table>
      <div class="pager">
        <button type="button" [disabled]="p.page <= 1" (click)="search(p.page - 1)">Previous</button>
        <span>Page {{ p.page }} of {{ pages(p) }}</span>
        <button type="button" [disabled]="p.page >= pages(p)" (click)="search(p.page + 1)">Next</button>
      </div>
    } @else {
      <p>Loading…</p>
    }
  `,
})
export class QuestionListPage {
  private readonly api = inject(Api);
  protected readonly topics = inject(Topics);

  protected readonly difficulties = DIFFICULTIES;
  protected readonly statuses = STATUSES;
  protected readonly origins = ORIGINS;
  protected readonly label = label;

  protected topicId: number | 'unassigned' | null = null;
  protected difficulty: Difficulty | null = null;
  protected status: QuestionStatus | null = null;
  protected origin: ContentOrigin | null = null;
  protected text = '';

  protected readonly page = signal<QuestionPageDto | null>(null);
  protected readonly error = signal(false);

  constructor() {
    void this.topics.load().catch(() => undefined);
    void this.search(1);
  }

  protected async search(page: number): Promise<void> {
    const params: AdminListQuestions$Params = { page, pageSize: 25 };
    if (this.topicId === 'unassigned') params.unassigned = true;
    else if (this.topicId !== null) params.topicId = this.topicId;
    if (this.difficulty) params.difficulty = this.difficulty;
    if (this.status) params.status = [this.status];
    if (this.origin) params.origin = this.origin;
    if (this.text.trim()) params.search = this.text.trim();

    try {
      this.page.set(await this.api.invoke(adminListQuestions, params));
      this.error.set(false);
    } catch {
      this.error.set(true);
    }
  }

  protected pages(page: QuestionPageDto): number {
    return Math.max(1, Math.ceil(page.total / page.pageSize));
  }
}
