import { Component, computed, input } from '@angular/core';
import { IonIcon } from '@ionic/angular';
import { addIcons } from 'ionicons';
import {
  colorPalette,
  earth,
  film,
  football,
  hardwareChip,
  hourglass,
  flask,
  paw,
  shuffle,
} from 'ionicons/icons';
import { Topic } from '../game/model';

const ICONS: Record<string, string> = {
  science: 'flask',
  history: 'hourglass',
  geography: 'earth',
  'arts-literature': 'color-palette',
  entertainment: 'film',
  sports: 'football',
  'nature-animals': 'paw',
  technology: 'hardware-chip',
};

/** A topic's icon on a circle of its color. Without a topic it stands for "My mix". Decorative. */
@Component({
  selector: 'dt-topic-icon',
  imports: [IonIcon],
  host: { 'aria-hidden': 'true', '[style.background]': 'topic()?.accentColor ?? null' },
  template: `<ion-icon [name]="icon()" />`,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: 40px;
      height: 40px;
      border-radius: 50%;
      background: var(--dt-night);
      color: var(--dt-on-night);
      font-size: 22px;
    }
  `,
})
export class TopicIcon {
  readonly topic = input<Topic | undefined>(undefined);
  protected readonly icon = computed(() => ICONS[this.topic()?.slug ?? ''] ?? 'shuffle');

  constructor() {
    addIcons({ colorPalette, earth, film, football, hardwareChip, hourglass, flask, paw, shuffle });
  }
}
