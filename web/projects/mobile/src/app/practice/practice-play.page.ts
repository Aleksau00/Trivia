import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  IonButton,
  IonButtons,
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
import { checkmarkCircle, close, closeCircle, flagOutline, refreshOutline } from 'ionicons/icons';
import { FeedbackService } from '../core/feedback.service';
import { difficultyLabel } from '../daily/play.page';
import {
  GameService,
  PracticeAnswerResult,
  PracticeQuestionView,
  PracticeResult,
} from '../game/game.service';
import { Confetti } from '../ui/confetti';
import { Owl } from '../ui/owl';
import { reaction } from '../ui/phrases';
import { TopicIcon } from '../ui/topic-icon';
import { tr } from '../core/i18n';

type Phase = 'loading' | 'question' | 'submitting' | 'revealed' | 'finished' | 'error';

/** An untimed practice round: question, reveal with its explanation, then the round's score (PRD §5.3). */
@Component({
  selector: 'dt-practice-play',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonIcon,
    IonContent,
    IonFooter,
    IonList,
    IonItem,
    IonLabel,
    IonSpinner,
    Confetti,
    Owl,
    TopicIcon,
  ],
  templateUrl: './practice-play.page.html',
  // The question and reveal look as they do in the Daily Challenge.
  styleUrls: ['../daily/play.page.scss', './practice-play.page.scss'],
})
export class PracticePlayPage {
  protected readonly tr = tr;
  private readonly game = inject(GameService);
  private readonly router = inject(Router);
  private readonly feedback = inject(FeedbackService);

  protected readonly phase = signal<Phase>('loading');
  protected readonly question = signal<PracticeQuestionView | null>(null);
  protected readonly answered = signal<PracticeAnswerResult | null>(null);
  protected readonly summary = signal<PracticeResult | null>(null);
  /** True once the player has said the question on screen is wrong. */
  protected readonly flagged = signal(false);
  protected readonly chosen = signal<number | null>(null);
  protected readonly errorMessage = signal('');
  protected readonly topic = computed(() => {
    const q = this.question();
    return q ? this.game.topic(q.topicId) : undefined;
  });
  protected readonly perfect = computed(() => {
    const s = this.summary();
    return !!s && s.correctCount === s.questionCount;
  });
  protected readonly reaction = reaction;
  protected readonly difficultyLabel = difficultyLabel;

  /** What Retry does after an error. */
  private again: () => Promise<void> = () => this.load();

  constructor() {
    addIcons({ checkmarkCircle, closeCircle, close, flagOutline, refreshOutline });
    void this.load();
  }

  /** Shows the next unanswered question, or the score once there is none. */
  protected async load(): Promise<void> {
    this.phase.set('loading');
    this.answered.set(null);
    this.chosen.set(null);
    this.flagged.set(false);
    try {
      const next = await this.game.nextPracticeQuestion();
      if (next.kind === 'notStarted') {
        await this.leave();
      } else if (next.kind === 'finished') {
        this.question.set(null);
        this.summary.set(next.result);
        this.phase.set('finished');
        if (this.perfect()) {
          this.feedback.play('celebrate');
        }
      } else {
        this.summary.set(null);
        this.question.set(next.question);
        this.phase.set('question');
      }
    } catch {
      this.fail(tr('Couldn’t load the question. Please try again.'), () => this.load());
    }
  }

  protected async answer(index: number): Promise<void> {
    const question = this.question();
    if (!question || (this.phase() !== 'question' && this.phase() !== 'error')) {
      return;
    }
    this.phase.set('submitting');
    this.chosen.set(index);
    this.feedback.play('tap');
    try {
      const result = await this.game.answerPractice(question.slotIndex, index);
      this.answered.set(result);
      this.phase.set('revealed');
      this.feedback.play(result.isCorrect ? 'correct' : 'wrong');
    } catch {
      this.fail(tr('Couldn’t save your answer. Please try again.'), () => this.answer(index));
    }
  }

  protected async retry(): Promise<void> {
    await this.again();
  }

  /** "This question is wrong": it won't be asked again (PRD FR-R1, FR-P5). */
  protected async flag(): Promise<void> {
    const question = this.question();
    if (question) {
      await this.game.hidePractice(question.slotIndex);
      this.flagged.set(true);
    }
  }

  /** Starts another round of the same kind as the one just finished. */
  protected async anotherRound(): Promise<void> {
    const topicId = this.summary()?.topicId ?? null;
    this.phase.set('loading');
    try {
      await this.game.startPractice(topicId);
    } catch {
      this.fail(tr('Couldn’t start another round.'), () => this.leave());
      return;
    }
    await this.load();
  }

  protected async leave(): Promise<void> {
    await this.router.navigateByUrl('/tabs/practice', { replaceUrl: true });
  }

  protected optionState(index: number): 'correct' | 'wrong' | 'idle' {
    const result = this.answered();
    if (!result) {
      return 'idle';
    }
    if (index === result.correctOptionIndex) {
      return 'correct';
    }
    return index === result.chosenOptionIndex ? 'wrong' : 'idle';
  }

  protected topicOf(topicId: number): string {
    return tr(this.game.topic(topicId)?.name ?? '');
  }

  private fail(message: string, again: () => Promise<void>): void {
    this.again = again;
    this.errorMessage.set(message);
    this.phase.set('error');
  }
}
