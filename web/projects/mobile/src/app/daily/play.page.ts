import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  IonButton,
  IonButtons,
  IonContent,
  IonFooter,
  IonHeader,
  IonIcon,
  IonProgressBar,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { checkmarkCircle, close, closeCircle, flagOutline, timeOutline } from 'ionicons/icons';
import { FeedbackService } from '../core/feedback.service';
import { ReminderService } from '../core/reminder.service';
import { AnswerResult, GameService, QuestionView } from '../game/game.service';
import { Owl } from '../ui/owl';
import { reaction } from '../ui/phrases';
import { TopicIcon } from '../ui/topic-icon';
import { tr } from '../core/i18n';

type Phase = 'loading' | 'question' | 'submitting' | 'revealed' | 'error';

/** How often the on-screen countdown updates. The game measures the time from when the question appeared (FR-D5). */
const TICK_MS = 100;

export function difficultyLabel(difficulty: string): string {
  return tr(difficulty.charAt(0).toUpperCase() + difficulty.slice(1));
}

/** One Daily Challenge question at a time, then the reveal with its explanation (PRD FR-D4 – FR-D6). */
@Component({
  selector: 'dt-daily-play',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonIcon,
    IonContent,
    IonFooter,
    IonProgressBar,
    IonSpinner,
    Owl,
    TopicIcon,
  ],
  templateUrl: './play.page.html',
  styleUrl: './play.page.scss',
})
export class PlayPage {
  protected readonly tr = tr;
  private readonly game = inject(GameService);
  private readonly router = inject(Router);
  private readonly feedback = inject(FeedbackService);
  private readonly reminders = inject(ReminderService);

  protected readonly phase = signal<Phase>('loading');
  protected readonly question = signal<QuestionView | null>(null);
  protected readonly result = signal<AnswerResult | null>(null);
  /** True once the player has said the question on screen is wrong. */
  protected readonly flagged = signal(false);
  protected readonly chosen = signal<number | null>(null);
  protected readonly remainingMs = signal(0);
  protected readonly errorMessage = signal('');

  protected readonly secondsLeft = computed(() => Math.ceil(this.remainingMs() / 1000));
  protected readonly timeShare = computed(() => {
    const q = this.question();
    return q ? this.remainingMs() / q.timeLimitMs : 0;
  });
  protected readonly topic = computed(() => {
    const q = this.question();
    return q ? this.game.topic(q.topicId) : undefined;
  });
  protected readonly reaction = reaction;
  protected readonly difficultyLabel = difficultyLabel;

  private deadline = 0;
  private timer: ReturnType<typeof setInterval> | undefined;
  /** An answer that couldn't be saved, kept so Retry can save it. */
  private unsaved: { question: QuestionView; choice: number | null } | null = null;

  constructor() {
    addIcons({ checkmarkCircle, closeCircle, close, flagOutline, timeOutline });
    inject(DestroyRef).onDestroy(() => this.stopTimer());
    void this.loadQuestion();
  }

  protected async loadQuestion(): Promise<void> {
    this.phase.set('loading');
    this.result.set(null);
    this.chosen.set(null);
    this.flagged.set(false);
    try {
      const next = await this.game.nextQuestion();
      if (next.kind === 'finished') {
        await this.showResults();
      } else if (next.kind === 'notStarted') {
        await this.leave();
      } else {
        this.question.set(next.question);
        this.phase.set('question');
        this.startTimer(next.question.remainingMs);
      }
    } catch {
      this.fail(tr('Couldn’t load the question. Please try again.'));
    }
  }

  /** Answers with the option at `index`, or with null when the timer ran out. */
  protected async answer(index: number | null): Promise<void> {
    const question = this.question();
    if (!question || this.phase() !== 'question') {
      return;
    }
    this.stopTimer();
    this.chosen.set(index);
    if (index !== null) {
      this.feedback.play('tap');
    }
    await this.submit(question, index);
  }

  /** After an error: saves a failed answer again (answering twice changes nothing), or reloads the question. */
  protected async retry(): Promise<void> {
    if (this.unsaved) {
      await this.submit(this.unsaved.question, this.unsaved.choice);
    } else {
      await this.loadQuestion();
    }
  }

  /** "This question is wrong": it won't be asked again (PRD FR-R1). */
  protected async flag(): Promise<void> {
    const question = this.question();
    if (question) {
      await this.game.hide(question.date, question.slotIndex);
      this.flagged.set(true);
    }
  }

  protected async next(): Promise<void> {
    if (this.result()?.attemptFinished) {
      await this.showResults();
    } else {
      await this.loadQuestion();
    }
  }

  protected async leave(): Promise<void> {
    this.stopTimer();
    await this.router.navigateByUrl('/tabs/today', { replaceUrl: true });
  }

  protected optionState(index: number): 'correct' | 'wrong' | 'idle' {
    const result = this.result();
    if (!result) {
      return 'idle';
    }
    if (index === result.correctOptionIndex) {
      return 'correct';
    }
    return index === result.chosenOptionIndex ? 'wrong' : 'idle';
  }

  private async submit(question: QuestionView, choice: number | null): Promise<void> {
    this.phase.set('submitting');
    this.unsaved = null;
    try {
      const result = await this.game.answer(question.date, question.slotIndex, choice);
      this.result.set(result);
      this.phase.set('revealed');
      if (result.attemptFinished) {
        // Today's reminder is no longer needed.
        void this.reminders.sync();
      }
      this.feedback.play(result.isCorrect ? 'correct' : 'wrong');
    } catch {
      this.unsaved = { question, choice };
      this.fail(tr('Couldn’t save your answer. Please try again.'));
    }
  }

  private async showResults(): Promise<void> {
    this.stopTimer();
    await this.router.navigateByUrl('/daily/result/today', { replaceUrl: true });
  }

  private startTimer(remainingMs: number): void {
    this.stopTimer();
    this.deadline = Date.now() + remainingMs;
    this.remainingMs.set(remainingMs);
    if (remainingMs <= 0) {
      void this.answer(null);
      return;
    }
    this.timer = setInterval(() => {
      const left = Math.max(0, this.deadline - Date.now());
      const before = this.secondsLeft();
      this.remainingMs.set(left);
      if (left > 0 && this.secondsLeft() < before && this.secondsLeft() <= 5) {
        this.feedback.play('tick');
      }
      if (left === 0) {
        void this.answer(null);
      }
    }, TICK_MS);
  }

  private stopTimer(): void {
    if (this.timer !== undefined) {
      clearInterval(this.timer);
      this.timer = undefined;
    }
  }

  private fail(message: string): void {
    this.stopTimer();
    this.errorMessage.set(message);
    this.phase.set('error');
  }
}
