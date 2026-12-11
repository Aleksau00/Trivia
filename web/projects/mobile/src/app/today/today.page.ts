import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { addIcons } from 'ionicons';
import { checkmark, chevronForward, close, flame, snow } from 'ionicons/icons';
import {
  IonButton,
  IonCard,
  IonCardContent,
  IonCardHeader,
  IonCardSubtitle,
  IonCardTitle,
  IonContent,
  IonHeader,
  IonIcon,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { NoQuestionsError } from '../game/daily-engine';
import { GameService, TodaySummary } from '../game/game.service';
import { NightSky } from '../ui/night-sky';
import { Owl, OwlPose } from '../ui/owl';
import { dateLocale, plural, tr } from '../core/i18n';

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
    IonIcon,
    RouterLink,
    IonButton,
    Owl,
    NightSky,
  ],
  templateUrl: './today.page.html',
  styleUrl: './today.page.scss',
})
export class TodayPage {
  protected readonly tr = tr;
  protected readonly plural = plural;
  private readonly game = inject(GameService);
  private readonly router = inject(Router);

  protected readonly state = signal<LoadState>('loading');
  protected readonly today = signal<TodaySummary | null>(null);
  protected readonly message = signal('');
  protected readonly starting = signal(false);
  protected readonly owl = computed<{ pose: OwlPose; says: string }>(() => {
    if (this.state() === 'error') {
      return { pose: 'oops', says: tr('Owl-ps, something broke.') };
    }
    switch (this.today()?.status) {
      case 'notStarted':
        return { pose: 'waving', says: tr('Ready for today’s five?') };
      case 'inProgress':
        return { pose: 'thinking', says: tr('Let’s finish this one!') };
      case 'completed':
      case 'incomplete':
        return { pose: 'sleepy', says: tr('All done! See you tomorrow.') };
      default:
        return { pose: 'idle', says: '' };
    }
  });

  protected readonly date = computed(() => {
    const iso = this.today()?.date;
    return iso
      ? new Date(`${iso}T00:00:00`).toLocaleDateString(dateLocale(), {
          weekday: 'long',
          day: 'numeric',
          month: 'long',
        })
      : '';
  });
  protected readonly markLabels = { right: 'correct', wrong: 'wrong', open: 'not answered' };

  constructor() {
    addIcons({ checkmark, close, flame, snow, chevronForward });
  }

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
      this.fail(tr('Something went wrong loading today’s challenge.'));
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
            ? tr('There are no questions left for your topics. Pick more topics in Profile.')
            : tr('Couldn’t start the challenge. Please try again.'),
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
