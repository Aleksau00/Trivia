import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { adminGetContentStats, Api, ContentStatsDto } from '@daily-trivia/shared';
import { Topics } from '../core/content';

/** PRD §11.3: content volume is the main operating constraint, so it gets the front page. */
@Component({
  selector: 'adm-dashboard',
  imports: [RouterLink],
  template: `
    <h1>Content</h1>
    @if (error()) {
      <p class="error" role="alert">Couldn't load the numbers. Is the API running?</p>
    } @else if (stats(); as s) {
      <p class="summary">
        <strong>{{ s.approvedTotal }}</strong> approved questions ·
        <strong>{{ toReview() }}</strong> waiting for review
        @if (toReview() > 0) {
          · <a routerLink="/review">Open the review queue</a>
        }
      </p>
      <table>
        <thead>
          <tr>
            <th scope="col">Topic</th>
            <th scope="col" class="num">Draft</th>
            <th scope="col" class="num">In review</th>
            <th scope="col" class="num">Approved</th>
            <th scope="col" class="num">Hidden / archived</th>
            <th scope="col" class="num">Days of daily content</th>
          </tr>
        </thead>
        <tbody>
          @for (row of s.topics; track row.topicId) {
            <tr>
              <th scope="row">{{ topics.name(row.topicId) }}</th>
              <td class="num">{{ row.draft }}</td>
              <td class="num">{{ row.inReview }}</td>
              <td class="num">{{ row.approved }}</td>
              <td class="num">{{ row.hidden + row.archived }}</td>
              <td class="num">
                {{ row.daysOfDailyContent }}
                @if (row.daysOfDailyContent < s.bufferAlertDays) {
                  <span class="badge warn">Low</span>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
      @if (s.unassigned > 0) {
        <p class="note">
          {{ s.unassigned }} questions have no topic yet (Open Trivia DB's General Knowledge). Claude assigns one when it
          enriches them, or set it in the question editor.
        </p>
      }
      <p class="hint">
        Days of daily content: how many more days each topic can fill its shared easy, medium and hard questions from
        approved questions not used yet. Below {{ s.bufferAlertDays }} days it is marked low (PRD §11.3).
      </p>
    } @else {
      <p>Loading…</p>
    }
  `,
})
export class DashboardPage {
  private readonly api = inject(Api);
  protected readonly topics = inject(Topics);

  protected readonly stats = signal<ContentStatsDto | null>(null);
  protected readonly error = signal(false);
  protected readonly toReview = computed(() =>
    (this.stats()?.topics ?? []).reduce((sum, t) => sum + t.draft + t.inReview, 0),
  );

  constructor() {
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      const [stats] = await Promise.all([this.api.invoke(adminGetContentStats), this.topics.load()]);
      this.stats.set(stats);
    } catch {
      this.error.set(true);
    }
  }
}
