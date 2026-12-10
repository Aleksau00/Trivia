import { InjectionToken } from '@angular/core';
import { Preferences } from '@capacitor/preferences';

/** Where progress lives between app launches. */
export interface ProgressStore {
  load(): Promise<string | null>;
  save(value: string): Promise<void>;
  /** Keeps a copy of saved data that couldn't be read, so it is never silently overwritten. */
  setAside(value: string): Promise<void>;
}

const KEY = 'dt.progress';

/** Capacitor Preferences: app storage on Android, localStorage in the browser. */
export class DeviceProgressStore implements ProgressStore {
  async load(): Promise<string | null> {
    return (await Preferences.get({ key: KEY })).value;
  }

  save(value: string): Promise<void> {
    return Preferences.set({ key: KEY, value });
  }

  setAside(value: string): Promise<void> {
    return Preferences.set({ key: `${KEY}.unreadable`, value });
  }
}

export const PROGRESS_STORE = new InjectionToken<ProgressStore>('PROGRESS_STORE', {
  providedIn: 'root',
  factory: () => new DeviceProgressStore(),
});
