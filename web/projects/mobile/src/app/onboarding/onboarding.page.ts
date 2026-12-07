import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import {
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonFooter,
  IonHeader,
  IonIcon,
  IonNote,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { checkmarkCircle, ellipseOutline } from 'ionicons/icons';
import { PlayerService } from '../core/player.service';

/**
 * Topic picker (PRD FR-T1, §12.3). First launch: welcome, pick topics, how the daily works, then play.
 * Opened from Profile with `?edit=1`, it edits the interests instead (FR-T2).
 */
@Component({
  selector: 'dt-onboarding',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonFooter,
    IonButton,
    IonIcon,
    IonNote,
    IonSpinner,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        @if (editing) {
          <ion-buttons slot="start">
            <ion-back-button defaultHref="/tabs/profile" />
          </ion-buttons>
        }
        <ion-title>{{ editing ? 'Your topics' : 'Welcome to Daily Trivia' }}</ion-title>
      </ion-toolbar>
    </ion-header>

    <ion-content class="ion-padding">
      @if (!editing) {
        <h1 class="intro">Pick the topics you love</h1>
      }
      <p class="hint">Choose at least one. Three or more keep your daily varied.</p>

      @if (loadError()) {
        <p class="error" role="alert">Can't reach the server. Check your connection and try again.</p>
        <ion-button fill="outline" (click)="load()">Retry</ion-button>
      } @else if (topics().length === 0) {
        <ion-spinner name="dots" aria-label="Loading topics" />
      } @else {
        <div class="grid" role="group" aria-label="Topics">
          @for (topic of topics(); track topic.id) {
            <button
              type="button"
              class="topic"
              role="checkbox"
              [attr.aria-checked]="selected().has(topic.id)"
              [class.selected]="selected().has(topic.id)"
              [style.--accent]="topic.accentColor"
              (click)="toggle(topic.id)"
            >
              <ion-icon [name]="selected().has(topic.id) ? 'checkmark-circle' : 'ellipse-outline'" aria-hidden="true" />
              <span>{{ topic.name }}</span>
            </button>
          }
        </div>
      }

      @if (!editing) {
        <section class="how" aria-labelledby="how-title">
          <h2 id="how-title">How the daily works</h2>
          <ul>
            <li>5 questions a day from your topics, from easy to hard.</li>
            <li>20 seconds per question. Faster right answers score more.</li>
            <li>One attempt per day, so make it count. A new one arrives at midnight.</li>
          </ul>
        </section>
      }
    </ion-content>

    <ion-footer>
      <ion-toolbar class="ion-padding-horizontal">
        @if (saveError()) {
          <ion-note color="danger" role="alert">Couldn't save your topics. Please try again.</ion-note>
        }
        <ion-button expand="block" [disabled]="selected().size === 0 || saving()" (click)="save()">
          {{ editing ? 'Save topics' : selectedLabel() }}
        </ion-button>
      </ion-toolbar>
    </ion-footer>
  `,
  styles: `
    .intro {
      margin-top: 0;
      font-size: 1.5rem;
    }
    .hint {
      color: var(--ion-color-medium);
    }
    .error {
      color: var(--ion-color-danger);
    }
    .grid {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 12px;
    }
    .topic {
      display: flex;
      align-items: center;
      gap: 8px;
      min-height: 56px;
      padding: 12px;
      border-radius: 14px;
      border: 2px solid var(--ion-color-light-shade);
      background: var(--ion-background-color);
      color: var(--ion-text-color);
      font: inherit;
      font-weight: 600;
      text-align: start;
    }
    .topic ion-icon {
      flex: none;
      font-size: 1.4rem;
      color: var(--ion-color-medium);
    }
    .topic.selected {
      border-color: var(--accent);
      background: color-mix(in srgb, var(--accent) 14%, transparent);
    }
    .topic.selected ion-icon {
      color: var(--accent);
    }
    .how h2 {
      font-size: 1.1rem;
      margin-top: 28px;
    }
    .how ul {
      padding-inline-start: 20px;
      color: var(--ion-color-step-600, var(--ion-color-medium));
    }
  `,
})
export class OnboardingPage {
  private readonly player = inject(PlayerService);
  private readonly router = inject(Router);

  protected readonly editing = inject(ActivatedRoute).snapshot.queryParamMap.has('edit');
  protected readonly topics = this.player.topics;
  protected readonly selected = signal(new Set<number>(this.player.me()?.interestTopicIds ?? []));
  protected readonly loadError = signal(false);
  protected readonly saving = signal(false);
  protected readonly saveError = signal(false);
  protected readonly selectedLabel = computed(() =>
    this.selected().size === 0 ? 'Pick at least one topic' : `Continue with ${this.selected().size}`,
  );

  constructor() {
    addIcons({ checkmarkCircle, ellipseOutline });
    void this.load();
  }

  protected async load(): Promise<void> {
    this.loadError.set(false);
    try {
      const [, me] = await Promise.all([this.player.loadTopics(), this.player.load()]);
      if (this.selected().size === 0) {
        this.selected.set(new Set(me.interestTopicIds));
      }
    } catch {
      this.loadError.set(true);
    }
  }

  protected toggle(topicId: number): void {
    this.selected.update((current) => {
      const next = new Set(current);
      if (!next.delete(topicId)) {
        next.add(topicId);
      }
      return next;
    });
  }

  protected async save(): Promise<void> {
    this.saving.set(true);
    this.saveError.set(false);
    try {
      await this.player.saveInterests([...this.selected()]);
      await this.router.navigateByUrl(this.editing ? '/tabs/profile' : '/tabs/today', { replaceUrl: true });
    } catch {
      this.saveError.set(true);
    } finally {
      this.saving.set(false);
    }
  }
}
