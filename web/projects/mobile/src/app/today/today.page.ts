import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  IonButton,
  IonCard,
  IonCardContent,
  IonCardHeader,
  IonCardSubtitle,
  IonCardTitle,
  IonContent,
  IonHeader,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { NoQuestionsError } from '../game/daily-engine';
import { GameService, TodaySummary } from '../game/game.service';

type LoadState = 'loading' | 'ready' | 'error';

/** Today tab: the Daily Challenge card (PRD §12.1). */
@Component({
  selector: 'dt-today',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonCard,
    IonCardHeader,
    IonCardTitle,
    IonCardSubtitle,
    IonCardContent,
    IonSpinner,
    IonButton,
  ],
  templateUrl: './today.page.html',
  styleUrl: './today.page.scss',
})
export class TodayPage {
  private readonly game = inject(GameService);
  private readonly router = inject(Router);

  protected readonly state = signal<LoadState>('loading');
  protected readonly today = signal<TodaySummary | null>(null);
  protected readonly message = signal('');
  protected readonly starting = signal(false);

  /** Ionic calls this each time the tab is shown, so the card is fresh after playing. */
  ionViewWillEnter(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    if (!this.today()) {
      this.state.set('loading');
    }
    try {
      this.today.set(await this.game.today());
      this.state.set('ready');
    } catch {
      this.fail('Something went wrong loading today’s challenge.');
    }
  }

  protected async play(): Promise<void> {
    if (this.today()?.status === 'notStarted') {
      this.starting.set(true);
      try {
        await this.game.start();
      } catch (error) {
        this.fail(
          error instanceof NoQuestionsError
            ? 'There are no questions left for your topics. Pick more topics in Profile.'
            : 'Couldn’t start the challenge. Please try again.',
        );
        return;
      } finally {
        this.starting.set(false);
      }
    }
    await this.router.navigateByUrl('/daily/play');
  }

  protected async showResults(): Promise<void> {
    await this.router.navigate(['/daily/result', this.today()!.date]);
  }

  private fail(message: string): void {
    this.message.set(message);
    this.state.set('error');
  }
}
