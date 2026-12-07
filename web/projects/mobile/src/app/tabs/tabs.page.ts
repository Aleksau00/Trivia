import { Component } from '@angular/core';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { personCircleOutline, schoolOutline, todayOutline, trophyOutline } from 'ionicons/icons';

@Component({
  selector: 'dt-tabs',
  imports: [IonTabs, IonTabBar, IonTabButton, IonIcon, IonLabel],
  template: `
    <ion-tabs>
      <ion-tab-bar slot="bottom">
        <ion-tab-button tab="today">
          <ion-icon name="today-outline" aria-hidden="true" />
          <ion-label>Today</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="practice">
          <ion-icon name="school-outline" aria-hidden="true" />
          <ion-label>Practice</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="leaderboards">
          <ion-icon name="trophy-outline" aria-hidden="true" />
          <ion-label>Leaderboards</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="profile">
          <ion-icon name="person-circle-outline" aria-hidden="true" />
          <ion-label>Profile</ion-label>
        </ion-tab-button>
      </ion-tab-bar>
    </ion-tabs>
  `,
})
export class TabsPage {
  constructor() {
    addIcons({ todayOutline, schoolOutline, trophyOutline, personCircleOutline });
  }
}
