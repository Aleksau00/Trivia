import { inject, Injectable } from '@angular/core';
import { GameService } from '../game/game.service';
import { atRiskTime, reminderTimes } from '../game/reminders';
import { NOTIFIER } from './notifier';

/** Keeps the phone's scheduled reminders in step with the settings and today's challenge (PRD §10). */
@Injectable({ providedIn: 'root' })
export class ReminderService {
  private readonly game = inject(GameService);
  private readonly notifier = inject(NOTIFIER);
  private queue: Promise<void> = Promise.resolve();

  /** Reschedules (FR-N5). A failure is ignored: a missed reminder must never break the game. */
  sync(): Promise<void> {
    // One at a time, so an older run can't overwrite a newer one.
    this.queue = this.queue.then(() => this.reschedule()).catch(() => undefined);
    return this.queue;
  }

  /** Turns the reminder on if the phone allows notifications. Returns whether it did. */
  async enable(): Promise<boolean> {
    const allowed = await this.notifier.ask().catch(() => false);
    await this.game.setReminder({ enabled: allowed, offered: true });
    await this.sync();
    return allowed;
  }

  async disable(): Promise<void> {
    await this.game.setReminder({ enabled: false, offered: true });
    await this.sync();
  }

  async setTime(time: string): Promise<void> {
    await this.game.setReminder({ time });
    await this.sync();
  }

  private async reschedule(): Promise<void> {
    const today = await this.game.today();
    const { enabled, time } = this.game.reminder();
    const on = enabled && (await this.notifier.allowed());
    const now = new Date();
    const done = today.status === 'completed';
    await this.notifier.replace(
      on ? reminderTimes(now, time, done) : [],
      on ? atRiskTime(now, today.streak, done) : null,
    );
  }
}
