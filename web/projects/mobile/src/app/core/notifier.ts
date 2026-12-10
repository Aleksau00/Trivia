import { InjectionToken } from '@angular/core';
import { Capacitor } from '@capacitor/core';
import { LocalNotifications } from '@capacitor/local-notifications';
import { GAME_CONFIG } from '../game/game-config';

/** The phone's notifications, kept behind an interface so tests can stand in for it. */
export interface Notifier {
  allowed(): Promise<boolean>;
  /** Shows the system's permission prompt if the player hasn't answered it yet. */
  ask(): Promise<boolean>;
  /** Cancels every scheduled reminder, then schedules one at each of `times`. */
  replace(times: readonly Date[]): Promise<void>;
}

const IDS = Array.from({ length: GAME_CONFIG.notifications.daysScheduled }, (_, i) => i + 1);

/** Local notifications on Android (PRD FR-N1). The browser has none, so there it never allows them. */
export class DeviceNotifier implements Notifier {
  async allowed(): Promise<boolean> {
    return (
      Capacitor.isNativePlatform() &&
      (await LocalNotifications.checkPermissions()).display === 'granted'
    );
  }

  async ask(): Promise<boolean> {
    return (
      Capacitor.isNativePlatform() &&
      (await LocalNotifications.requestPermissions()).display === 'granted'
    );
  }

  async replace(times: readonly Date[]): Promise<void> {
    if (!Capacitor.isNativePlatform()) {
      return;
    }
    await LocalNotifications.cancel({ notifications: IDS.map((id) => ({ id })) });
    if (times.length > 0) {
      await LocalNotifications.schedule({
        notifications: times.map((at, i) => ({
          id: IDS[i],
          title: 'Hoot is waiting',
          body: 'Today’s five questions are ready.',
          // Inexact is enough for a reminder, and needs no extra permission (FR-N5).
          schedule: { at, allowWhileIdle: true },
          isExactNotification: false,
        })),
      });
    }
  }
}

export const NOTIFIER = new InjectionToken<Notifier>('NOTIFIER', {
  providedIn: 'root',
  factory: () => new DeviceNotifier(),
});
