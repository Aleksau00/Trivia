import { Component, inject, signal } from '@angular/core';
import { Api, getTopics, TopicDto } from '@daily-trivia/shared';

/**
 * Admin web app shell (PRD §11.6). The question bank, review queue and scheduler arrive in E2;
 * for now it shows the topics to prove the shared API client works.
 */
@Component({
  selector: 'adm-root',
  template: `
    <header>
      <h1>Daily Trivia · Admin</h1>
    </header>
    <main>
      <h2>Topics</h2>
      @if (error()) {
        <p class="error">Can't reach the API at http://localhost:5080. Is it running?</p>
      } @else {
        <table>
          <thead>
            <tr><th>Id</th><th>Slug</th><th>Name</th><th>Color</th></tr>
          </thead>
          <tbody>
            @for (topic of topics(); track topic.id) {
              <tr>
                <td>{{ topic.id }}</td>
                <td><code>{{ topic.slug }}</code></td>
                <td>{{ topic.name }}</td>
                <td><span class="swatch" [style.background]="topic.accentColor"></span>{{ topic.accentColor }}</td>
              </tr>
            } @empty {
              <tr><td colspan="4">Loading…</td></tr>
            }
          </tbody>
        </table>
      }
    </main>
  `,
  styleUrl: './app.scss',
})
export class App {
  private readonly api = inject(Api);

  protected readonly topics = signal<TopicDto[]>([]);
  protected readonly error = signal(false);

  constructor() {
    this.api.invoke(getTopics).then(
      (topics) => this.topics.set(topics),
      () => this.error.set(true),
    );
  }
}
