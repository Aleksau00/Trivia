import { Component } from '@angular/core';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { personCircleOutline, schoolOutline, todayOutline } from 'ionicons/icons';
import { tr } from '../core/i18n';

@Component({
  selector: 'dt-tabs',
  imports: [IonTabs, IonTabBar, IonTabButton, IonIcon, IonLabel],
  template: `
    <ion-tabs>
      <ion-tab-bar slot="bottom">
        <ion-tab-button tab="today">
          <ion-icon name="today-outline" aria-hidden="true" />
          <ion-label>{{ tr('Today') }}</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="practice">
          <ion-icon name="school-outline" aria-hidden="true" />
          <ion-label>{{ tr('Practice') }}</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="profile">
          <ion-icon name="person-circle-outline" aria-hidden="true" />
          <ion-label>{{ tr('Profile') }}</ion-label>
        </ion-tab-button>
      </ion-tab-bar>
    </ion-tabs>
  `,
})
export class TabsPage {
  protected readonly tr = tr;
  constructor() {
    addIcons({ todayOutline, schoolOutline, personCircleOutline });
  }
}
