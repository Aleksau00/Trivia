import { InjectionToken } from '@angular/core';
import { Capacitor } from '@capacitor/core';
import { LocalNotifications } from '@capacitor/local-notifications';
import { GAME_CONFIG } from '../game/game-config';
import { tr } from './i18n';

/** The phone's notifications, kept behind an interface so tests can stand in for it. */
export interface Notifier {
  allowed(): Promise<boolean>;
  /** Shows the system's permission prompt if the player hasn't answered it yet. */
  ask(): Promise<boolean>;
  /** Cancels everything scheduled, then schedules a reminder at each of `times` and the streak nudge. */
  replace(times: readonly Date[], atRisk: Date | null): Promise<void>;
}

const IDS = Array.from({ length: GAME_CONFIG.notifications.daysScheduled }, (_, i) => i + 1);
const AT_RISK_ID = 100;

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

  async replace(times: readonly Date[], atRisk: Date | null): Promise<void> {
    if (!Capacitor.isNativePlatform()) {
      return;
    }
    await LocalNotifications.cancel({ notifications: [...IDS, AT_RISK_ID].map((id) => ({ id })) });
    const notifications = times.map((at, i) =>
      notification(IDS[i], at, tr('Hoot is waiting'), tr('Today’s five questions are ready.')),
    );
    if (atRisk) {
      notifications.push(
        notification(
          AT_RISK_ID,
          atRisk,
          tr('Your streak is at risk!'),
          tr('Play before midnight to keep it.'),
        ),
      );
    }
    if (notifications.length > 0) {
      await LocalNotifications.schedule({ notifications });
    }
  }
}

/** Inexact is enough for a reminder, and needs no extra permission (FR-N5). */
function notification(id: number, at: Date, title: string, body: string) {
  return { id, title, body, schedule: { at, allowWhileIdle: true }, isExactNotification: false };
}

export const NOTIFIER = new InjectionToken<Notifier>('NOTIFIER', {
  providedIn: 'root',
  factory: () => new DeviceNotifier(),
});
