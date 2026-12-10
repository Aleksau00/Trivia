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
