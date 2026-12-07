import { InjectionToken } from '@angular/core';
import { Capacitor } from '@capacitor/core';
import { SecureStoragePlugin } from 'capacitor-secure-storage-plugin';
import type { AuthTokensDto } from '@daily-trivia/shared';

/** Where the player's tokens live between app launches. */
export interface SessionStore {
  load(): Promise<AuthTokensDto | null>;
  save(session: AuthTokensDto): Promise<void>;
  clear(): Promise<void>;
}

const KEY = 'dt.session';

/**
 * Android Keystore-backed secure storage on a device (PRD FR-A1).
 * In the browser (`ng serve`, development only) it falls back to localStorage.
 */
export class DeviceSessionStore implements SessionStore {
  private readonly native = Capacitor.isNativePlatform();

  async load(): Promise<AuthTokensDto | null> {
    try {
      const raw = this.native
        ? (await SecureStoragePlugin.get({ key: KEY })).value
        : localStorage.getItem(KEY);
      return raw ? (JSON.parse(raw) as AuthTokensDto) : null;
    } catch {
      // The plugin rejects when the key does not exist yet.
      return null;
    }
  }

  async save(session: AuthTokensDto): Promise<void> {
    const raw = JSON.stringify(session);
    if (this.native) {
      await SecureStoragePlugin.set({ key: KEY, value: raw });
    } else {
      localStorage.setItem(KEY, raw);
    }
  }

  async clear(): Promise<void> {
    if (this.native) {
      await SecureStoragePlugin.remove({ key: KEY }).catch(() => undefined);
    } else {
      localStorage.removeItem(KEY);
    }
  }
}

export const SESSION_STORE = new InjectionToken<SessionStore>('SESSION_STORE', {
  providedIn: 'root',
  factory: () => new DeviceSessionStore(),
});
