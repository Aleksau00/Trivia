import { Component, inject, signal } from '@angular/core';
import {
  IonButton,
  IonCard,
  IonCardContent,
  IonCardHeader,
  IonCardSubtitle,
  IonCardTitle,
  IonChip,
  IonContent,
  IonHeader,
  IonLabel,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { Api, ApiConfiguration, getTopics, TopicDto } from '@daily-trivia/shared';

type ApiStatus = 'loading' | 'connected' | 'unreachable';

/**
 * Today tab. In M0 it proves the app talks to the local API by listing the topics;
 * the Daily Challenge card arrives in M1 (PRD §17.2).
 */
@Component({
  selector: 'dt-today',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonCard,
    IonCardHeader,
    IonCardTitle,
    IonCardSubtitle,
    IonCardContent,
    IonChip,
    IonLabel,
    IonSpinner,
    IonButton,
  ],
  templateUrl: './today.page.html',
  styleUrl: './today.page.scss',
})
export class TodayPage {
  private readonly api = inject(Api);

  protected readonly apiUrl = inject(ApiConfiguration).rootUrl;
  protected readonly status = signal<ApiStatus>('loading');
  protected readonly topics = signal<TopicDto[]>([]);

  constructor() {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.status.set('loading');
    try {
      this.topics.set(await this.api.invoke(getTopics));
      this.status.set('connected');
    } catch {
      this.status.set('unreachable');
    }
  }
}
