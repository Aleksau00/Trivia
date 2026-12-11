import { Component, computed, inject, signal } from '@angular/core';
import {
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { flame, lockClosed, snow, trophy } from 'ionicons/icons';
import { GAME_CONFIG } from '../game/game-config';
import { maxScore } from '../game/daily-engine';
import { GameService, Overview } from '../game/game.service';
import { addDays } from '../game/practice-engine';
import { TopicIcon } from '../ui/topic-icon';
import { dateLocale, tr } from '../core/i18n';

const MARK_LABELS = { played: 'played', frozen: 'saved by a freeze', missed: 'missed' };

/** The progress dashboard: streak, level, scores, topic mastery and achievements (PRD §6.3). */
@Component({
  selector: 'dt-stats',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonIcon,
    IonSpinner,
    IonButton,
    TopicIcon,
  ],
  templateUrl: './stats.page.html',
  styleUrl: './stats.page.scss',
})
export class StatsPage {
  protected readonly tr = tr;
  private readonly game = inject(GameService);

  protected readonly data = signal<Overview | null>(null);
  protected readonly failed = signal(false);
  protected readonly maxScore = maxScore();

  /** The last weeks as a grid that starts on a Monday and ends today (FR-S4). */
  protected readonly calendar = computed(() => {
    const d = this.data();
    if (!d) {
      return [];
    }
    const weekday = (new Date(`${d.today}T00:00:00`).getDay() + 6) % 7;
    const first = addDays(d.today, -weekday - 28);
    return Array.from({ length: 29 + weekday }, (_, i) => {
      const date = addDays(first, i);
      const mark = d.streak.days[date];
      const label = new Date(`${date}T00:00:00`).toLocaleDateString(dateLocale(), {
        day: 'numeric',
        month: 'long',
      });
      return {
        date,
        day: Number(date.slice(8)),
        mark: mark ?? 'none',
        label: `${label}: ${tr(mark ? MARK_LABELS[mark] : 'not played')}`,
      };
    });
  });

  protected readonly topics = computed(() => {
    const d = this.data();
    return this.game.topics().map((topic) => {
      const stats = d?.topics.get(topic.id);
      const mastery = stats?.mastery ?? 0;
      const next = stats ? stats.nextRankAt : GAME_CONFIG.mastery.ranks[1].from;
      return {
        topic,
        rank: stats?.rank ?? GAME_CONFIG.mastery.ranks[0].name,
        mastery,
        next,
        share: next === null ? 1 : mastery / next,
        answered: stats?.answered ?? 0,
        accuracy: percent(stats?.correct, stats?.answered),
        recent: percent(stats?.recentCorrect, stats?.recentAnswered),
      };
    });
  });

  protected readonly earnedCount = computed(
    () => this.data()?.achievements.filter((a) => a.earned).length ?? 0,
  );
  protected readonly percent = percent;

  constructor() {
    addIcons({ flame, snow, trophy, lockClosed });
  }

  ionViewWillEnter(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      this.data.set(await this.game.overview());
    } catch {
      this.failed.set(true);
    }
  }
}

/** A whole percentage, or null when there's nothing to take it of. */
function percent(part: number | undefined, whole: number | undefined): number | null {
  return whole ? Math.round(((part ?? 0) / whole) * 100) : null;
}
