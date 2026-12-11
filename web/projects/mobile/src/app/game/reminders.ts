import { GAME_CONFIG } from './game-config';

/**
 * When the coming reminders should fire (PRD FR-N2): once a day at `time` (HH:mm, local),
 * leaving out today if its challenge is done or the time has already passed.
 */
export function reminderTimes(now: Date, time: string, doneToday: boolean): Date[] {
  const [hours, minutes] = time.split(':').map(Number);
  const times: Date[] = [];
  for (let day = 0; times.length < GAME_CONFIG.notifications.daysScheduled; day++) {
    // Built from calendar parts, so the clock time holds across daylight saving changes.
    const at = new Date(now.getFullYear(), now.getMonth(), now.getDate() + day, hours, minutes);
    if (at > now && !(day === 0 && doneToday)) {
      times.push(at);
    }
  }
  return times;
}

/**
 * The next "your streak is at risk" nudge (PRD FR-N3): tonight if today is still unplayed, or tomorrow
 * night once it is done. Null when there is no streak worth saving.
 */
export function atRiskTime(now: Date, streak: number, doneToday: boolean): Date | null {
  const { atRiskTime: time, atRiskMinStreak } = GAME_CONFIG.notifications;
  const [hours, minutes] = time.split(':').map(Number);
  const at = new Date(now.getFullYear(), now.getMonth(), now.getDate() + (doneToday ? 1 : 0), hours, minutes);
  return streak >= atRiskMinStreak && at > now ? at : null;
}
