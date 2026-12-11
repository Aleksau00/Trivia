import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  IonButton,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { playCircleOutline, refreshOutline } from 'ionicons/icons';
import { NoQuestionsError } from '../game/daily-engine';
import { GameService, PracticeSummary } from '../game/game.service';
import { Owl } from '../ui/owl';
import { TopicIcon } from '../ui/topic-icon';
import { plural, tr } from '../core/i18n';

/** Practice tab: start "My mix" or one topic, and see how many mistakes are due for review (PRD §12.1). */
@Component({
  selector: 'dt-practice',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonLabel,
    IonNote,
    IonIcon,
    IonButton,
    IonSpinner,
    Owl,
    TopicIcon,
  ],
  template: `
    <ion-header [translucent]="true">
      <ion-toolbar>
        <ion-title>{{ tr('Practice') }}</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content [fullscreen]="true">
      @if (summary(); as s) {
        <div class="intro">
          <dt-owl
            [pose]="s.dueCount === 0 ? 'happy' : 'thinking'"
            [says]="tr('No timer here. Take it easy!')"
          />
          <p>{{ tr('Rounds of 5 questions with no timer. Play as many as you like.') }}</p>
          <p class="due" data-testid="due-count">
            <ion-icon name="refresh-outline" aria-hidden="true" />
            @if (s.dueCount === 0) {
              {{ tr('No mistakes due for review.') }}
            } @else {
              {{ plural(s.dueCount, 'mistake') }}
            }
          </p>
        </div>

        @if (message()) {
          <p class="problem" role="alert">{{ message() }}</p>
        }

        <ion-list lines="none" class="dt-cards">
          @if (s.unfinished; as round) {
            <ion-item button class="continue" [disabled]="starting()" (click)="resume()">
              <ion-icon
                slot="start"
                name="play-circle-outline"
                color="primary"
                aria-hidden="true"
              />
              <ion-label class="ion-text-wrap">
                <h2>{{ tr('Continue your round') }}</h2>
                <p>
                  {{
                    tr('{name} · {done} of {total} answered', {
                      name: roundName(round.topicId),
                      done: round.answeredCount,
                      total: round.questionCount,
                    })
                  }}
                </p>
              </ion-label>
            </ion-item>
          }

          <ion-list-header>
            <ion-label>{{ tr('Start a new round') }}</ion-label>
          </ion-list-header>
          <ion-item button class="mix" [disabled]="starting()" (click)="start(null)">
            <dt-topic-icon slot="start" />
            <ion-label class="ion-text-wrap">
              <h2>{{ tr('My mix') }}</h2>
              <p>{{ tr('All your topics') }}</p>
            </ion-label>
          </ion-item>
          @for (topic of topics(); track topic.id) {
            <ion-item button class="topic" [disabled]="starting()" (click)="start(topic.id)">
              <dt-topic-icon slot="start" [topic]="topic" />
              <ion-label class="ion-text-wrap"
                ><h2>{{ tr(topic.name) }}</h2></ion-label
              >
              @if (s.dueByTopic[topic.id]; as due) {
                <ion-note slot="end">{{ tr('{n} to review', { n: due }) }}</ion-note>
              }
            </ion-item>
          }
        </ion-list>
      } @else if (failed()) {
        <div class="intro">
          <p role="alert">{{ tr('Something went wrong loading practice.') }}</p>
          <ion-button fill="outline" (click)="load()">{{ tr('Try again') }}</ion-button>
        </div>
      } @else {
        <div class="intro">
          <ion-spinner name="dots" [attr.aria-label]="tr('Loading practice')" />
        </div>
      }
    </ion-content>
  `,
  styles: `
    .intro {
      padding: 0 16px;
    }
    .due {
      display: flex;
      align-items: center;
      gap: 8px;
      font-weight: 700;
    }
    .problem {
      margin: 0 16px 8px;
      color: var(--ion-color-danger);
    }
    dt-topic-icon {
      margin-inline-end: 14px;
    }
    h2 {
      font-weight: 800;
    }
  `,
})
export class PracticePage {
  protected readonly tr = tr;
  protected readonly plural = plural;
  private readonly game = inject(GameService);
  private readonly router = inject(Router);

  protected readonly summary = signal<PracticeSummary | null>(null);
  protected readonly failed = signal(false);
  protected readonly starting = signal(false);
  protected readonly message = signal('');
  protected readonly topics = computed(() =>
    this.game.topics().filter((t) => this.game.interests().includes(t.id)),
  );

  constructor() {
    addIcons({ playCircleOutline, refreshOutline });
  }

  /** Ionic calls this each time the tab is shown, so the counts are fresh after playing. */
  ionViewWillEnter(): void {
    this.message.set('');
    void this.load();
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      this.summary.set(await this.game.practiceSummary());
    } catch {
      this.summary.set(null);
      this.failed.set(true);
    }
  }

  protected roundName(topicId: number | null): string {
    return tr(topicId === null ? 'My mix' : (this.game.topic(topicId)?.name ?? ''));
  }

  protected async start(topicId: number | null): Promise<void> {
    if (this.starting()) {
      return;
    }
    this.starting.set(true);
    this.message.set('');
    try {
      await this.game.startPractice(topicId);
      await this.resume();
    } catch (error) {
      this.message.set(
        error instanceof NoQuestionsError
          ? tr('There aren’t enough questions left for a round. Pick more topics in Profile.')
          : tr('Couldn’t start a round. Please try again.'),
      );
    } finally {
      this.starting.set(false);
    }
  }

  protected async resume(): Promise<void> {
    await this.router.navigateByUrl('/practice/play');
  }
}
