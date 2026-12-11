import { Component, DestroyRef, effect, inject } from '@angular/core';
import { IonApp, IonRouterOutlet } from '@ionic/angular';
import { ReminderService } from './core/reminder.service';
import { GameService } from './game/game.service';

@Component({
  selector: 'dt-root',
  imports: [IonApp, IonRouterOutlet],
  template: `
    <ion-app>
      <ion-router-outlet />
    </ion-app>
  `,
})
export class App {
  constructor() {
    const reminders = inject(ReminderService);
    const game = inject(GameService);
    // The in-app reduced-motion setting (PRD §12.5); styles.scss does the rest.
    effect(() => document.documentElement.classList.toggle('dt-reduce-motion', game.reduceMotion()));
    // Reschedule when the app opens and each time it comes back to the screen (FR-N5).
    const onVisible = () => {
      if (document.visibilityState === 'visible') {
        void reminders.sync();
      }
    };
    document.addEventListener('visibilitychange', onVisible);
    inject(DestroyRef).onDestroy(() => document.removeEventListener('visibilitychange', onVisible));
    void reminders.sync();
  }
}
