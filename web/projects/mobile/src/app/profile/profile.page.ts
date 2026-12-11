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
import { ShareService } from '../core/share.service';
import { localDate } from '../game/daily-engine';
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
        <ion-item button routerLink="/stats" detail="true">
          <ion-label>
            <h2>Your progress</h2>
            <p>Streak, level, topics and achievements</p>
          </ion-label>
        </ion-item>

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

        <ion-item>
          <ion-toggle [checked]="extendedTime()" (ionChange)="setExtendedTime($event.detail.checked)">
            Extra time (30 seconds)
          </ion-toggle>
        </ion-item>
        <ion-item>
          <ion-toggle [checked]="reduceMotion()" (ionChange)="setReduceMotion($event.detail.checked)">
            Reduce motion
          </ion-toggle>
        </ion-item>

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
          <ion-label>Backup</ion-label>
        </ion-list-header>
        <ion-item>
          <ion-label class="ion-text-wrap">Keep a copy of your progress somewhere safe.</ion-label>
          <ion-button slot="end" fill="clear" (click)="saveBackup()">Save</ion-button>
          <ion-button slot="end" fill="clear" (click)="file.click()">Restore</ion-button>
          <input #file type="file" accept=".json,application/json" hidden (change)="restore(file)" />
        </ion-item>
        @if (backupNote()) {
          <ion-item>
            <ion-label class="ion-text-wrap" role="status">{{ backupNote() }}</ion-label>
          </ion-item>
        }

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
  private readonly sharing = inject(ShareService);

  protected readonly extendedTime = this.game.extendedTime;
  protected readonly reduceMotion = this.game.reduceMotion;
  protected readonly backupNote = signal('');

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

  protected async setExtendedTime(on: boolean): Promise<void> {
    if (on !== this.extendedTime()) {
      await this.game.setExtendedTime(on);
    }
  }

  protected async setReduceMotion(on: boolean): Promise<void> {
    if (on !== this.reduceMotion()) {
      await this.game.setReduceMotion(on);
    }
  }

  protected async saveBackup(): Promise<void> {
    const saved = await this.sharing.file(
      `daily-trivia-backup-${localDate()}.json`,
      await this.game.backup(),
    );
    this.backupNote.set(saved ? '' : 'The backup wasn’t saved.');
  }

  protected async restore(input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    input.value = '';
    if (!file || !confirm('Replace your current progress with this backup?')) {
      return;
    }
    const restored = await this.game.restore(await file.text());
    this.backupNote.set(restored ? 'Progress restored.' : 'That file isn’t a Daily Trivia backup.');
    await this.reminders.sync();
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
