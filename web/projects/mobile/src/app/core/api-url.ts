import { Capacitor } from '@capacitor/core';
import { environment } from '../../environments/environment';

/** Resolves the API base URL for the current platform (see environment.ts). */
export function resolveApiUrl(platform: string = Capacitor.getPlatform()): string {
  if (environment.apiUrl) {
    return environment.apiUrl;
  }
  // The Android emulator reaches the host machine's localhost through 10.0.2.2.
  return platform === 'android' ? 'http://10.0.2.2:5080' : 'http://localhost:5080';
}
