import { Component, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  IonButton,
  IonContent,
  IonFooter,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { checkmarkCircle, closeCircle, timeOutline } from 'ionicons/icons';
import { Api, DailyResultDto, DailyResultSlotDto, getDailyResult, getDailyToday } from '@daily-trivia/shared';
import { PlayerService } from '../core/player.service';
import { difficultyLabel } from './play.page';

/** Results screen (PRD FR-D8). Streak, XP, rank and achievements join it in later milestones. */
@Component({
  selector: 'dt-daily-result',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonFooter,
    IonButton,
    IonIcon,
    IonList,
    IonItem,
    IonLabel,
    IonSpinner,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-title>Results</ion-title>
      </ion-toolbar>
    </ion-header>

    <ion-content class="ion-padding">
      @if (result(); as r) {
        <section class="summary">
          <p class="label">{{ r.status === 'incomplete' ? 'Not finished in time' : 'Your score' }}</p>
          <p class="score" data-testid="result-score">{{ r.score }}<span> / {{ r.maxScore }}</span></p>
          <p>{{ r.correctCount }} of {{ r.questionCount }} correct · {{ seconds(r.totalElapsedMs) }} s in total</p>
        </section>

        <ion-list lines="full">
          @for (slot of r.slots; track slot.slotIndex) {
            <ion-item>
              <ion-icon
                slot="start"
                [name]="slot.isCorrect ? 'checkmark-circle' : slot.timedOut ? 'time-outline' : 'close-circle'"
                [color]="slot.isCorrect ? 'success' : 'danger'"
                aria-hidden="true"
              />
              <ion-label class="ion-text-wrap">
                <p class="meta">
                  Q{{ slot.slotIndex + 1 }} · {{ difficultyLabel(slot.difficulty) }} · {{ topicName(slot) }}
                </p>
                <h3>{{ slot.prompt }}</h3>
                <p>
                  <strong>{{ verdict(slot) }}</strong>
                  @if (!slot.isCorrect) {
                    · Answer: {{ slot.correctAnswer }}
                  }
                </p>
              </ion-label>
              <div slot="end" class="points">
                <strong>{{ slot.points }}</strong>
                @if (slot.elapsedMs !== null && slot.elapsedMs !== undefined) {
                  <span>{{ seconds(slot.elapsedMs) }} s</span>
                }
              </div>
            </ion-item>
          }
        </ion-list>
      } @else if (failed()) {
        <p role="alert">Couldn't load the results.</p>
        <ion-button fill="outline" (click)="load()">Try again</ion-button>
      } @else {
        <ion-spinner name="dots" aria-label="Loading results" />
      }
    </ion-content>

    <ion-footer>
      <ion-toolbar class="ion-padding-horizontal">
        <ion-button expand="block" (click)="done()">Back to Today</ion-button>
      </ion-toolbar>
    </ion-footer>
  `,
  styles: `
    .summary {
      text-align: center;
      margin-bottom: 16px;
    }
    .label {
      margin: 0;
      color: var(--ion-color-medium);
    }
    .score {
      margin: 4px 0;
      font-size: 3rem;
      font-weight: 800;
    }
    .score span {
      font-size: 1.25rem;
      font-weight: 600;
      color: var(--ion-color-medium);
    }
    .meta {
      font-size: 0.8rem;
    }
    .points {
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      font-variant-numeric: tabular-nums;
    }
    .points span {
      font-size: 0.8rem;
      color: var(--ion-color-medium);
    }
  `,
})
export class ResultPage {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly player = inject(PlayerService);

  /** A local date (yyyy-MM-dd) or "today"; bound from the route. */
  readonly date = input.required<string>();

  protected readonly result = signal<DailyResultDto | null>(null);
  protected readonly failed = signal(false);
  protected readonly difficultyLabel = difficultyLabel;

  constructor() {
    addIcons({ checkmarkCircle, closeCircle, timeOutline });
    void this.player.loadTopics().catch(() => undefined);
  }

  ionViewWillEnter(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      const date = this.date() === 'today' ? (await this.api.invoke(getDailyToday)).localDate : this.date();
      this.result.set(await this.api.invoke(getDailyResult, { date }));
    } catch {
      this.failed.set(true);
    }
  }

  protected topicName(slot: DailyResultSlotDto): string {
    return this.player.topic(slot.topicId)?.name ?? '';
  }

  protected verdict(slot: DailyResultSlotDto): string {
    if (slot.isCorrect) {
      return 'Correct';
    }
    if (slot.timedOut) {
      return 'Time ran out';
    }
    return slot.answered ? 'Wrong' : 'Not answered';
  }

  protected seconds(ms: number): string {
    return (ms / 1000).toFixed(1);
  }

  protected async done(): Promise<void> {
    await this.router.navigateByUrl('/tabs/today', { replaceUrl: true });
  }
}
