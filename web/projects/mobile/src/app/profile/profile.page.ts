import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  IonButton,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonTitle,
  IonToggle,
  IonToolbar,
} from '@ionic/angular';
import { FeedbackService } from '../core/feedback.service';
import { ReminderService } from '../core/reminder.service';
import { GameService } from '../game/game.service';
import { Owl } from '../ui/owl';

/** Profile tab: topics, flagged questions and credits (PRD §12.1). Stats join it in milestone M3. */
@Component({
  selector: 'dt-profile',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonLabel,
    IonButton,
    IonNote,
    IonToggle,
    IonInput,
    RouterLink,
    Owl,
  ],
  template: `
    <ion-header [translucent]="true">
      <ion-toolbar>
        <ion-title>Profile</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content [fullscreen]="true">
      <ion-list lines="none" class="dt-cards">
        <ion-list-header>
          <ion-label>Settings</ion-label>
        </ion-list-header>
        <ion-item>
          <ion-toggle [checked]="soundsOn()" (ionChange)="setSounds($event.detail.checked)">
            Sounds and vibration
          </ion-toggle>
        </ion-item>
        <ion-item>
          <ion-toggle
            class="reminder"
            [checked]="reminder().enabled"
            (ionChange)="setReminder($event.detail.checked)"
          >
            Daily reminder
          </ion-toggle>
        </ion-item>
        @if (reminder().enabled) {
          <ion-item>
            <ion-input
              type="time"
              label="Remind me at"
              [value]="reminder().time"
              (ionChange)="setTime($event.detail.value)"
            />
          </ion-item>
        }
        @if (blocked()) {
          <ion-item>
            <ion-label class="ion-text-wrap" color="danger" role="alert">
              Notifications are blocked. Allow them in your phone’s settings, then try again.
            </ion-label>
          </ion-item>
        }

        <ion-list-header>
          <ion-label>Your topics</ion-label>
        </ion-list-header>
        <ion-item>
          <ion-label class="ion-text-wrap">{{ topicNames() }}</ion-label>
          <ion-button slot="end" fill="clear" routerLink="/onboarding" [queryParams]="{ edit: 1 }"
            >Edit</ion-button
          >
        </ion-item>

        <ion-list-header>
          <ion-label>Questions you marked as wrong</ion-label>
        </ion-list-header>
        @for (question of hidden(); track question.id) {
          <ion-item>
            <ion-label class="ion-text-wrap">
              <h3>{{ question.prompt }}</h3>
              <p>Listed answer: {{ question.answer }} (question {{ question.id }})</p>
            </ion-label>
          </ion-item>
        } @empty {
          <ion-item>
            <dt-owl slot="start" [small]="true" pose="happy" />
            <ion-label class="ion-text-wrap" color="medium">
              None. Use “This question is wrong” after answering one.
            </ion-label>
          </ion-item>
        }
      </ion-list>
      <ion-note class="credits">{{ attribution() }} Font: Nunito, SIL Open Font License.</ion-note>
    </ion-content>
  `,
  styles: `
    .credits {
      display: block;
      padding: 16px;
      font-size: 0.8rem;
    }
  `,
})
export class ProfilePage {
  private readonly game = inject(GameService);

  private readonly feedback = inject(FeedbackService);
  private readonly reminders = inject(ReminderService);

  protected readonly hidden = this.game.hidden;
  protected readonly soundsOn = this.game.soundsOn;
  protected readonly reminder = this.game.reminder;
  /** True after the phone refused to allow notifications. */
  protected readonly blocked = signal(false);
  protected readonly attribution = this.game.attribution;
  protected readonly topicNames = computed(() => {
    const ids = this.game.interests();
    return this.game
      .topics()
      .filter((t) => ids.includes(t.id))
      .map((t) => t.name)
      .join(', ');
  });

  constructor() {
    void this.game.ready().catch(() => undefined);
  }

  protected async setReminder(on: boolean): Promise<void> {
    // The toggle also reports changes the app made itself.
    if (on === this.reminder().enabled) {
      return;
    }
    if (!on) {
      await this.reminders.disable();
      return;
    }
    this.blocked.set(false);
    if (!(await this.reminders.enable())) {
      this.blocked.set(true);
      // Flip the switch back: the saved value never changed, so Angular wouldn't do it.
      const toggle = document.querySelector<HTMLIonToggleElement>('ion-toggle.reminder');
      if (toggle) {
        toggle.checked = false;
      }
    }
  }

  protected async setTime(time: string | number | null | undefined): Promise<void> {
    if (typeof time === 'string' && /^\d\d:\d\d/.test(time)) {
      await this.reminders.setTime(time.slice(0, 5));
    }
  }

  protected async setSounds(on: boolean): Promise<void> {
    await this.game.setSounds(on);
    this.feedback.play('correct');
  }
}
