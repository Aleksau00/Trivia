import { inject, Injectable, signal } from '@angular/core';
import { Api, getMe, getTopics, MeDto, TopicDto, updateInterests, updateTimeZone } from '@daily-trivia/shared';
import { deviceTimeZone } from './auth.service';

/** The signed-in player's profile and the topic catalog, shared by every screen. */
@Injectable({ providedIn: 'root' })
export class PlayerService {
  private readonly api = inject(Api);

  readonly me = signal<MeDto | null>(null);
  readonly topics = signal<TopicDto[]>([]);

  /** Loads the profile (once per app run unless forced) and keeps the stored time zone in step with the device. */
  async load(force = false): Promise<MeDto> {
    const cached = this.me();
    if (cached && !force) {
      return cached;
    }

    let me = await this.api.invoke(getMe);
    const zone = deviceTimeZone();
    if (me.timeZone !== zone) {
      // The server accepts one change per 24 h (PRD FR-Z3); if refused, keep playing in the stored zone.
      me = await this.api.invoke(updateTimeZone, { body: { timeZone: zone } }).catch(() => me);
    }
    this.me.set(me);
    return me;
  }

  async loadTopics(): Promise<TopicDto[]> {
    if (this.topics().length === 0) {
      this.topics.set(await this.api.invoke(getTopics));
    }
    return this.topics();
  }

  topic(id: number): TopicDto | undefined {
    return this.topics().find((t) => t.id === id);
  }

  async saveInterests(topicIds: number[]): Promise<MeDto> {
    const me = await this.api.invoke(updateInterests, { body: { topicIds } });
    this.me.set(me);
    return me;
  }
}
