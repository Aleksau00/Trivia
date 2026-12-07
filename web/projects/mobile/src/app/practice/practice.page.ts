import { Component } from '@angular/core';
import { IonContent, IonHeader, IonText, IonTitle, IonToolbar } from '@ionic/angular';

@Component({
  selector: 'dt-practice',
  imports: [IonHeader, IonToolbar, IonTitle, IonContent, IonText],
  template: `
    <ion-header [translucent]="true">
      <ion-toolbar>
        <ion-title>Practice</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content [fullscreen]="true" class="ion-padding">
      <ion-text color="medium">
        <p>Untimed practice rounds and mistake review arrive in milestone M2.</p>
      </ion-text>
    </ion-content>
  `,
})
export class PracticePage {}