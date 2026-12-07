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
import { checkmarkCircle, close, closeCircle, timeOutline } from 'ionicons/icons';
import {
  AnswerResultDto,
  Api,
  DailyQuestionDto,
  getDailyQuestion,
  submitDailyAnswer,
} from '@daily-trivia/shared';
import { PlayerService } from '../core/player.service';
import { problemCode } from '../core/problem';

type Phase = 'loading' | 'question' | 'submitting' | 'revealed' | 'error';

/** How often the on-screen countdown updates. The server keeps the authoritative clock (PRD FR-D5). */
const TICK_MS = 100;

export function difficultyLabel(difficulty: string): string {
  return difficulty.charAt(0).toUpperCase() + difficulty.slice(1);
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
  ],
  templateUrl: './play.page.html',
  styleUrl: './play.page.scss',
})
export class PlayPage {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly player = inject(PlayerService);

  protected readonly phase = signal<Phase>('loading');
  protected readonly question = signal<DailyQuestionDto | null>(null);
  protected readonly result = signal<AnswerResultDto | null>(null);
  protected readonly chosen = signal<number | null>(null);
  protected readonly remainingMs = signal(0);
  protected readonly errorMessage = signal('');

  protected readonly secondsLeft = computed(() => Math.ceil(this.remainingMs() / 1000));
  protected readonly timeShare = computed(() => {
    const q = this.question();
    return q ? this.remainingMs() / q.timeLimitMs : 0;
  });
  protected readonly topicName = computed(() => {
    const q = this.question();
    return q ? (this.player.topics().find((t) => t.id === q.topicId)?.name ?? '') : '';
  });
  protected readonly difficultyLabel = difficultyLabel;

  private deadline = 0;
  private timer: ReturnType<typeof setInterval> | undefined;
  /** An answer whose request failed, kept so Retry can re-send it. */
  private unsent: { slotIndex: number; optionIndex: number | null } | null = null;

  constructor() {
    addIcons({ checkmarkCircle, closeCircle, close, timeOutline });
    inject(DestroyRef).onDestroy(() => this.stopTimer());
    void this.player.loadTopics().catch(() => undefined);
    void this.loadQuestion();
  }

  protected async loadQuestion(): Promise<void> {
    this.phase.set('loading');
    this.result.set(null);
    this.chosen.set(null);
    try {
      const question = await this.api.invoke(getDailyQuestion);
      this.question.set(question);
      this.phase.set('question');
      this.startTimer(question.remainingMs);
    } catch (error) {
      const code = problemCode(error);
      if (code === 'daily_finished') {
        await this.showResults();
      } else if (code === 'daily_not_started') {
        await this.leave();
      } else {
        this.fail('Couldn’t load the question. Check your connection and try again.');
      }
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
    await this.send(question.slotIndex, index);
  }

  /**
   * After an error: re-sends a failed answer (answers are idempotent on the server, so a duplicate is harmless),
   * or loads the question again.
   */
  protected async retry(): Promise<void> {
    if (this.unsent) {
      await this.send(this.unsent.slotIndex, this.unsent.optionIndex);
    } else {
      await this.loadQuestion();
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

  private async send(slotIndex: number, optionIndex: number | null): Promise<void> {
    this.phase.set('submitting');
    this.unsent = null;
    try {
      this.result.set(await this.api.invoke(submitDailyAnswer, { body: { slotIndex, optionIndex } }));
      this.phase.set('revealed');
    } catch {
      this.unsent = { slotIndex, optionIndex };
      this.fail('Your answer didn’t reach the server. Check your connection and try again.');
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
      this.remainingMs.set(left);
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
