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
import { Api, DailyTodayDto, getDailyToday, startDaily } from '@daily-trivia/shared';
import { isUnreachable, problemCode } from '../core/problem';

type LoadState = 'loading' | 'ready' | 'error';

/** Today tab: the Daily Challenge card (PRD §12.2). */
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
  private readonly api = inject(Api);
  private readonly router = inject(Router);

  protected readonly state = signal<LoadState>('loading');
  protected readonly today = signal<DailyTodayDto | null>(null);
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
      this.today.set(await this.api.invoke(getDailyToday));
      this.state.set('ready');
    } catch (error) {
      this.message.set(
        isUnreachable(error)
          ? "Can't reach the server. Check your connection and try again."
          : 'Something went wrong loading today’s challenge.',
      );
      this.state.set('error');
    }
  }

  protected async play(): Promise<void> {
    const today = this.today();
    if (today?.status === 'notStarted') {
      this.starting.set(true);
      try {
        this.today.set(await this.api.invoke(startDaily));
      } catch (error) {
        this.message.set(
          problemCode(error) === 'daily_unavailable'
            ? 'Today’s questions are not ready yet. Please try again later.'
            : 'Couldn’t start the challenge. Please try again.',
        );
        this.state.set('error');
        return;
      } finally {
        this.starting.set(false);
      }
    }
    await this.router.navigateByUrl('/daily/play');
  }

  protected async showResults(): Promise<void> {
    await this.router.navigate(['/daily/result', this.today()!.localDate]);
  }
}
