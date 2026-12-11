import { Component, computed, inject, input, signal } from '@angular/core';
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
import { ReminderService } from '../core/reminder.service';
import { ShareService } from '../core/share.service';
import { shareCard } from '../game/share-card';
import {
  checkmarkCircle,
  closeCircle,
  flame,
  shareSocial,
  timeOutline,
  trophy,
} from 'ionicons/icons';
import { localDate } from '../game/daily-engine';
import { DailyResult, GameService, ResultSlot } from '../game/game.service';
import { Confetti } from '../ui/confetti';
import { CountUp } from '../ui/count-up';
import { NightSky } from '../ui/night-sky';
import { Owl } from '../ui/owl';
import { difficultyLabel } from './play.page';
import { tr } from '../core/i18n';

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
        <ion-title>{{ tr('Results') }}</ion-title>
      </ion-toolbar>
    </ion-header>

    <ion-content class="ion-padding">
      @if (result(); as r) {
        @if (r.correctCount === r.questionCount || r.streakRecord) {
          <dt-confetti />
        }
        <dt-owl class="dt-bounce-in" [pose]="owlPose(r)" [says]="owlSays(r)" />

        <section class="summary dt-slide-up">
          <dt-night-sky />
          <p class="label">
            {{ r.status === 'incomplete' ? tr('Not finished in time') : tr('Your score') }}
          </p>
          <p class="score" data-testid="result-score">
            <dt-count-up [value]="r.score" /><span> / {{ r.maxScore }}</span>
          </p>
          <p>
            {{
              tr('{correct} of {total} correct · {seconds} s in total', {
                correct: r.correctCount,
                total: r.questionCount,
                seconds: seconds(r.totalElapsedMs),
              })
            }}
          </p>
        </section>

        <section class="rewards dt-slide-up">
          <p>
            <ion-icon name="flame" aria-hidden="true" />
            <strong
              >{{ tr('{n}-day streak', { n: r.streak })
              }}{{ r.streakRecord ? tr(', a new record!') : '' }}</strong
            >
          </p>
          <p>
            <strong>+{{ r.xp }} XP</strong>
          </p>
          @for (a of r.achievements; track a.id) {
            <p class="dt-bounce-in">
              <ion-icon name="trophy" aria-hidden="true" />
              <span>
                <strong>{{
                  tr('{name} unlocked · +{xp} XP', { name: tr(a.name), xp: a.xp })
                }}</strong>
              </span>
            </p>
          }
          <ion-button expand="block" color="secondary" (click)="share(r)">
            <ion-icon slot="start" name="share-social" aria-hidden="true" />
            {{ tr('Share') }}
          </ion-button>
          @if (shareNote()) {
            <p role="status">{{ shareNote() }}</p>
          }
        </section>

        @if (offerReminder()) {
          <section class="offer" aria-labelledby="offer-title">
            <h2 id="offer-title">{{ tr('Want a reminder tomorrow?') }}</h2>
            <p>
              {{
                tr('I can give you a hoot at {time} if you haven’t played yet.', {
                  time: reminderTime(),
                })
              }}
            </p>
            <ion-button class="remind" (click)="remindMe()">{{ tr('Remind me') }}</ion-button>
            <ion-button class="no-thanks" fill="clear" (click)="noReminder()">{{
              tr('No thanks')
            }}</ion-button>
          </section>
        } @else if (reminderAnswer()) {
          <p class="offer" role="status">{{ reminderAnswer() }}</p>
        }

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
                  {{ slot.slotIndex + 1 }}. · {{ difficultyLabel(slot.difficulty) }} ·
                  {{ topicName(slot) }}
                </p>
                <h3>{{ slot.prompt }}</h3>
                <p>
                  <strong>{{ verdict(slot) }}</strong>
                  @if (!slot.isCorrect) {
                    · {{ tr('Answer: {answer}', { answer: slot.correctAnswer }) }}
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
        <p role="alert">{{ tr("Couldn't load the results.") }}</p>
        <ion-button fill="outline" (click)="load()">{{ tr('Try again') }}</ion-button>
      } @else {
        <ion-spinner name="dots" [attr.aria-label]="tr('Loading results')" />
      }
    </ion-content>

    <ion-footer>
      <ion-toolbar class="ion-padding-horizontal">
        <ion-button expand="block" (click)="done()">{{ tr('Back to Today') }}</ion-button>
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
    .rewards {
      margin: 0 0 16px;
      padding: 16px;
      border-radius: var(--dt-radius-card);
      background: var(--dt-card);
      box-shadow: var(--dt-shadow-card);
    }
    .rewards p {
      display: flex;
      align-items: center;
      gap: 8px;
      margin: 0 0 8px;
    }
    .rewards p ion-icon {
      flex: none;
      font-size: 1.4rem;
      color: var(--ion-color-secondary-shade);
    }
    .offer {
      margin: 0 0 16px;
      padding: 16px;
      border-radius: var(--dt-radius-card);
      background: var(--dt-card);
      box-shadow: var(--dt-shadow-card);
    }
    .offer h2 {
      margin: 0;
      font-size: 1.25rem;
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
  protected readonly tr = tr;
  private readonly game = inject(GameService);
  private readonly router = inject(Router);
  private readonly feedback = inject(FeedbackService);
  private readonly reminders = inject(ReminderService);
  private readonly sharing = inject(ShareService);
  protected readonly shareNote = signal('');

  /** Offered once, after a finished challenge (FR-N4). */
  protected readonly offerReminder = computed(() => !this.game.reminder().offered);
  protected readonly reminderAnswer = signal('');

  /** A local date (yyyy-MM-dd) or "today"; bound from the route. */
  readonly date = input.required<string>();

  protected readonly result = signal<DailyResult | null>(null);
  protected readonly failed = signal(false);
  protected readonly difficultyLabel = difficultyLabel;

  constructor() {
    addIcons({ checkmarkCircle, closeCircle, timeOutline, flame, trophy, shareSocial });
  }

  protected async share(result: DailyResult): Promise<void> {
    const outcome = await this.sharing.text(shareCard(result));
    this.shareNote.set(outcome === 'copied' ? tr('Copied. Paste it anywhere.') : '');
  }

  protected reminderTime(): string {
    return this.game.reminder().time;
  }

  protected async remindMe(): Promise<void> {
    const on = await this.reminders.enable();
    this.reminderAnswer.set(
      on
        ? tr('Reminder on. You can change the time in Profile.')
        : tr(
            'Notifications are blocked. Allow them in your phone’s settings, then turn the reminder on in Profile.',
          ),
    );
  }

  protected async noReminder(): Promise<void> {
    await this.reminders.disable();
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
    return tr(lines[this.owlPose(r)]);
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
    return tr(this.game.topic(slot.topicId)?.name ?? '');
  }

  protected verdict(slot: ResultSlot): string {
    if (slot.isCorrect) {
      return tr('Correct');
    }
    if (slot.timedOut) {
      return tr('Time ran out');
    }
    return tr(slot.answered ? 'Wrong' : 'Not answered');
  }

  protected seconds(ms: number): string {
    return (ms / 1000).toFixed(1);
  }

  protected async done(): Promise<void> {
    await this.router.navigateByUrl('/tabs/today', { replaceUrl: true });
  }
}
