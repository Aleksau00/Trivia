import { TestBed } from '@angular/core/testing';
import { GameService } from '../game/game.service';
import { PROGRESS_STORE } from '../game/progress-store';
import { QUESTION_BANK } from '../game/question-bank';
import { MemoryStore, testBank } from '../game/testing';
import { NOTIFIER } from './notifier';
import { ReminderService } from './reminder.service';

describe('ReminderService', () => {
  let permission: boolean;
  let scheduled: readonly Date[];

  beforeEach(() => {
    permission = true;
    scheduled = [];
    TestBed.configureTestingModule({
      providers: [
        { provide: QUESTION_BANK, useValue: async () => testBank() },
        { provide: PROGRESS_STORE, useValue: new MemoryStore() },
        {
          provide: NOTIFIER,
          useValue: {
            allowed: async () => permission,
            ask: async () => permission,
            replace: async (times: readonly Date[]) => {
              scheduled = times;
            },
          },
        },
      ],
    });
  });

  it('schedules nothing until the player turns it on (FR-N4)', async () => {
    await TestBed.inject(ReminderService).sync();

    expect(scheduled).toHaveLength(0);
  });

  it('schedules when turned on, at the chosen time, and cancels when turned off', async () => {
    const reminders = TestBed.inject(ReminderService);

    expect(await reminders.enable()).toBe(true);
    await reminders.setTime('08:15');
    expect(scheduled.length).toBeGreaterThan(0);
    expect(scheduled[0].getHours()).toBe(8);
    expect(scheduled[0].getMinutes()).toBe(15);

    await reminders.disable();
    expect(scheduled).toHaveLength(0);
  });

  it('stays off when the phone refuses permission', async () => {
    permission = false;

    expect(await TestBed.inject(ReminderService).enable()).toBe(false);

    expect(TestBed.inject(GameService).reminder()).toMatchObject({ enabled: false, offered: true });
    expect(scheduled).toHaveLength(0);
  });
});
