import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  IonButton,
  IonContent,
  IonHeader,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonText,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { PlayerService } from '../core/player.service';

@Component({
  selector: 'dt-profile',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonLabel,
    IonButton,
    IonText,
    RouterLink,
  ],
  template: `
    <ion-header [translucent]="true">
      <ion-toolbar>
        <ion-title>Profile</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content [fullscreen]="true">
      <ion-list>
        <ion-item>
          @if (me(); as me) {
            <ion-label>
              <h2>{{ me.displayName }}</h2>
              <p>{{ me.isGuest ? 'Guest account' : 'Linked account' }} · {{ me.timeZone }}</p>
            </ion-label>
          } @else {
            <ion-label color="medium">Can't reach the server right now.</ion-label>
          }
        </ion-item>
        <ion-list-header>
          <ion-label>Your topics</ion-label>
        </ion-list-header>
        <ion-item>
          <ion-label class="ion-text-wrap">{{ topicNames() }}</ion-label>
          <ion-button slot="end" fill="clear" routerLink="/onboarding" [queryParams]="{ edit: 1 }">Edit</ion-button>
        </ion-item>
      </ion-list>
      <ion-text color="medium" class="ion-padding">
        <p class="ion-padding-horizontal">Stats, topic mastery, achievements and settings arrive in milestones M2-M3.</p>
      </ion-text>
    </ion-content>
  `,
})
export class ProfilePage {
  private readonly player = inject(PlayerService);

  protected readonly me = this.player.me;
  protected readonly topicNames = computed(() => {
    const ids = this.me()?.interestTopicIds ?? [];
    return this.player.topics().filter((t) => ids.includes(t.id)).map((t) => t.name).join(', ');
  });

  constructor() {
    void this.player.loadTopics().catch(() => undefined);
  }
}
