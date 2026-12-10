import { GAME_CONFIG } from './game-config';
import { reminderTimes } from './reminders';

describe('reminderTimes', () => {
  const noon = new Date(2026, 11, 10, 12, 0);

  it('starts today when the time is still ahead, one a day (FR-N2)', () => {
    const times = reminderTimes(noon, '19:00', false);

    expect(times).toHaveLength(GAME_CONFIG.notifications.daysScheduled);
    expect(times[0]).toEqual(new Date(2026, 11, 10, 19, 0));
    expect(times[1]).toEqual(new Date(2026, 11, 11, 19, 0));
  });

  it('skips today once the challenge is done (FR-N2)', () => {
    expect(reminderTimes(noon, '19:00', true)[0]).toEqual(new Date(2026, 11, 11, 19, 0));
  });

  it('starts tomorrow when the time has passed', () => {
    expect(reminderTimes(noon, '08:30', false)[0]).toEqual(new Date(2026, 11, 11, 8, 30));
  });
});
