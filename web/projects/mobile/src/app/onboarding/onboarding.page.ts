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
import { FeedbackService } from '../core/feedback.service';
import { GameService } from '../game/game.service';
import { Owl } from '../ui/owl';
import { TopicIcon } from '../ui/topic-icon';
import { tr } from '../core/i18n';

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
    Owl,
    TopicIcon,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        @if (editing) {
          <ion-buttons slot="start">
            <ion-back-button defaultHref="/tabs/profile" />
          </ion-buttons>
        }
        <ion-title>{{ editing ? tr('Your topics') : tr('Welcome to Kvizu') }}</ion-title>
      </ion-toolbar>
    </ion-header>

    <ion-content class="ion-padding">
      @if (!editing) {
        <dt-owl class="dt-bounce-in" pose="waving" [says]="tr('Hi, I’m Hoot!')" />
        <h1 class="intro">{{ tr('Pick the topics you love') }}</h1>
      }
      <p class="hint">{{ tr('Choose at least one. Three or more keep your daily varied.') }}</p>

      @if (loadError()) {
        <p class="error" role="alert">{{ tr("Couldn't load the questions. Please try again.") }}</p>
        <ion-button fill="outline" (click)="load()">{{ tr('Retry') }}</ion-button>
      } @else if (topics().length === 0) {
        <ion-spinner name="dots" [attr.aria-label]="tr('Loading topics')" />
      } @else {
        <div class="grid" role="group" [attr.aria-label]="tr('Topics')">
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
              <dt-topic-icon [topic]="topic" />
              <span class="name">{{ tr(topic.name) }}</span>
              <ion-icon
                [name]="selected().has(topic.id) ? 'checkmark-circle' : 'ellipse-outline'"
                aria-hidden="true"
              />
            </button>
          }
        </div>
      }

      @if (!editing) {
        <section class="how" aria-labelledby="how-title">
          <h2 id="how-title">{{ tr('How the daily works') }}</h2>
          <ul>
            <li>{{ tr('5 questions a day from your topics, from easy to hard.') }}</li>
            <li>{{ tr('20 seconds per question. Faster right answers score more.') }}</li>
            <li>
              {{ tr('One attempt per day, so make it count. A new one arrives at midnight.') }}
            </li>
          </ul>
        </section>
      }
    </ion-content>

    <ion-footer>
      <ion-toolbar class="ion-padding-horizontal">
        @if (saveError()) {
          <ion-note color="danger" role="alert">{{
            tr("Couldn't save your topics. Please try again.")
          }}</ion-note>
        }
        <ion-button expand="block" [disabled]="selected().size === 0 || saving()" (click)="save()">
          {{ editing ? tr('Save topics') : selectedLabel() }}
        </ion-button>
      </ion-toolbar>
    </ion-footer>
  `,
  styles: `
    .intro {
      margin-top: 12px;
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
      position: relative;
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: 8px;
      min-height: 104px;
      padding: 12px;
      border-radius: var(--dt-radius-card);
      border: 3px solid var(--dt-edge);
      border-bottom-width: 6px;
      background: var(--dt-card);
      color: var(--ion-text-color);
      font: inherit;
      font-weight: 800;
      text-align: start;
      transition: transform var(--dt-motion-tap) var(--dt-ease-spring);
    }
    .topic:active {
      transform: scale(0.95);
    }
    .topic > ion-icon {
      position: absolute;
      top: 10px;
      right: 10px;
      font-size: 1.5rem;
      color: var(--ion-color-medium);
    }
    .topic.selected {
      border-color: var(--accent);
      background: color-mix(in srgb, var(--accent) 16%, var(--dt-card));
      animation: dt-pop var(--dt-motion-enter) var(--dt-ease-spring);
    }
    .topic.selected > ion-icon {
      color: var(--ion-text-color);
    }
    .how h2 {
      font-size: 1.1rem;
      margin-top: 28px;
    }
    .how ul {
      padding-inline-start: 20px;
      color: var(--ion-color-medium);
    }
  `,
})
export class OnboardingPage {
  protected readonly tr = tr;
  private readonly game = inject(GameService);
  private readonly router = inject(Router);
  private readonly feedback = inject(FeedbackService);

  protected readonly editing = inject(ActivatedRoute).snapshot.queryParamMap.has('edit');
  protected readonly topics = this.game.topics;
  protected readonly selected = signal(new Set<number>(this.game.interests()));
  protected readonly loadError = signal(false);
  protected readonly saving = signal(false);
  protected readonly saveError = signal(false);
  protected readonly selectedLabel = computed(() =>
    this.selected().size === 0
      ? tr('Pick at least one topic')
      : tr('Continue with {n}', { n: this.selected().size }),
  );

  constructor() {
    addIcons({ checkmarkCircle, ellipseOutline });
    void this.load();
  }

  protected async load(): Promise<void> {
    this.loadError.set(false);
    try {
      await this.game.ready();
      if (this.selected().size === 0) {
        this.selected.set(new Set(this.game.interests()));
      }
    } catch {
      this.loadError.set(true);
    }
  }

  protected toggle(topicId: number): void {
    this.feedback.play('tap');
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
      await this.game.saveInterests([...this.selected()]);
      await this.router.navigateByUrl(this.editing ? '/tabs/profile' : '/tabs/today', {
        replaceUrl: true,
      });
    } catch {
      this.saveError.set(true);
    } finally {
      this.saving.set(false);
    }
  }
}
