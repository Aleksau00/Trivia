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
  IonNote,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { GameService } from '../game/game.service';

/** Profile tab: topics, flagged questions and credits (PRD §12.1). Stats join it in milestone M3. */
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
    IonNote,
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
        <ion-list-header>
          <ion-label>Your topics</ion-label>
        </ion-list-header>
        <ion-item>
          <ion-label class="ion-text-wrap">{{ topicNames() }}</ion-label>
          <ion-button slot="end" fill="clear" routerLink="/onboarding" [queryParams]="{ edit: 1 }">Edit</ion-button>
        </ion-item>

        <ion-list-header>
          <ion-label>Questions you marked as wrong</ion-label>
        </ion-list-header>
        @for (question of hidden(); track question.id) {
          <ion-item>
            <ion-label class="ion-text-wrap">
              <h3>{{ question.prompt }}</h3>
              <p>Listed answer: {{ question.answer }} (question {{ question.id }})</p>
            </ion-label>
          </ion-item>
        } @empty {
          <ion-item>
            <ion-label color="medium">None. Use “This question is wrong” after answering one.</ion-label>
          </ion-item>
        }
      </ion-list>
      <ion-note class="credits">{{ attribution() }}</ion-note>
    </ion-content>
  `,
  styles: `
    .credits {
      display: block;
      padding: 16px;
      font-size: 0.8rem;
    }
  `,
})
export class ProfilePage {
  private readonly game = inject(GameService);

  protected readonly hidden = this.game.hidden;
  protected readonly attribution = this.game.attribution;
  protected readonly topicNames = computed(() => {
    const ids = this.game.interests();
    return this.game
      .topics()
      .filter((t) => ids.includes(t.id))
      .map((t) => t.name)
      .join(', ');
  });

  constructor() {
    void this.game.ready().catch(() => undefined);
  }
}
