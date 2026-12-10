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
import { FeedbackService } from '../core/feedback.service';
import { checkmarkCircle, closeCircle, timeOutline } from 'ionicons/icons';
import { localDate } from '../game/daily-engine';
import { DailyResult, GameService, ResultSlot } from '../game/game.service';
import { Confetti } from '../ui/confetti';
import { CountUp } from '../ui/count-up';
import { NightSky } from '../ui/night-sky';
import { Owl } from '../ui/owl';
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
    Confetti,
    CountUp,
    NightSky,
    Owl,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-title>Results</ion-title>
      </ion-toolbar>
    </ion-header>

    <ion-content class="ion-padding">
      @if (result(); as r) {
        @if (r.correctCount === r.questionCount) {
          <dt-confetti />
        }
        <dt-owl class="dt-bounce-in" [pose]="owlPose(r)" [says]="owlSays(r)" />

        <section class="summary dt-slide-up">
          <dt-night-sky />
          <p class="label">
            {{ r.status === 'incomplete' ? 'Not finished in time' : 'Your score' }}
          </p>
          <p class="score" data-testid="result-score">
            <dt-count-up [value]="r.score" /><span> / {{ r.maxScore }}</span>
          </p>
          <p>
            {{ r.correctCount }} of {{ r.questionCount }} correct ·
            {{ seconds(r.totalElapsedMs) }} s in total
          </p>
        </section>

        <ion-list lines="none" class="dt-cards">
          @for (slot of r.slots; track slot.slotIndex) {
            <ion-item class="dt-slide-up" [style.animation-delay.ms]="slot.slotIndex * 90">
              <ion-icon
                slot="start"
                [name]="
                  slot.isCorrect
                    ? 'checkmark-circle'
                    : slot.timedOut
                      ? 'time-outline'
                      : 'close-circle'
                "
                [color]="slot.isCorrect ? 'success' : 'danger'"
                aria-hidden="true"
              />
              <ion-label class="ion-text-wrap">
                <p class="meta">
                  Q{{ slot.slotIndex + 1 }} · {{ difficultyLabel(slot.difficulty) }} ·
                  {{ topicName(slot) }}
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
                @if (slot.elapsedMs !== null) {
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
    dt-owl {
      justify-content: center;
      margin-bottom: 16px;
    }
    .summary {
      text-align: start;
      margin-bottom: 16px;
      padding: 16px;
      border-radius: var(--dt-radius-card);
      position: relative;
      overflow: hidden;
      background: var(--dt-night);
      color: var(--dt-on-night);
    }
    .summary p {
      position: relative;
    }
    .summary p {
      margin: 0;
    }
    .summary .score {
      margin: 4px 0;
      font-size: 3rem;
      font-weight: 800;
      color: var(--dt-moon);
    }
    .score span {
      color: var(--dt-on-night);
      font-size: 1.25rem;
      font-weight: 600;
    }
    ion-list.dt-cards {
      padding: 0;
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
  private readonly game = inject(GameService);
  private readonly router = inject(Router);
  private readonly feedback = inject(FeedbackService);

  /** A local date (yyyy-MM-dd) or "today"; bound from the route. */
  readonly date = input.required<string>();

  protected readonly result = signal<DailyResult | null>(null);
  protected readonly failed = signal(false);
  protected readonly difficultyLabel = difficultyLabel;

  constructor() {
    addIcons({ checkmarkCircle, closeCircle, timeOutline });
  }

  ionViewWillEnter(): void {
    void this.load();
  }

  protected owlPose(r: DailyResult): 'cheering' | 'happy' | 'oops' {
    if (r.correctCount === r.questionCount) {
      return 'cheering';
    }
    return r.correctCount * 2 > r.questionCount ? 'happy' : 'oops';
  }

  protected owlSays(r: DailyResult): string {
    const lines = {
      cheering: 'A perfect score!',
      happy: 'Great job today!',
      oops: 'Tomorrow’s a new chance!',
    };
    return lines[this.owlPose(r)];
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      const result = await this.game.result(this.date() === 'today' ? localDate() : this.date());
      if (result) {
        this.result.set(result);
        if (result.correctCount === result.questionCount) {
          this.feedback.play('celebrate');
        }
      } else {
        await this.done();
      }
    } catch {
      this.failed.set(true);
    }
  }

  protected topicName(slot: ResultSlot): string {
    return this.game.topic(slot.topicId)?.name ?? '';
  }

  protected verdict(slot: ResultSlot): string {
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
