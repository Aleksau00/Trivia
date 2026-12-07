import { Injectable, signal } from '@angular/core';
import type { AdminTokenDto } from '@daily-trivia/shared';

const KEY = 'dt.admin';

/**
 * The admin's session token. It lives in sessionStorage, so closing the browser tab signs out,
 * and it is never refreshed: after it expires (8 hours) the admin signs in again.
 */
@Injectable({ providedIn: 'root' })
export class AdminSession {
  private readonly session = signal<AdminTokenDto | null>(this.read());

  token(): string | null {
    const session = this.session();
    if (!session || Date.parse(session.expiresAt) <= Date.now()) {
      return null;
    }
    return session.accessToken;
  }

  isSignedIn(): boolean {
    return this.token() !== null;
  }

  start(session: AdminTokenDto): void {
    sessionStorage.setItem(KEY, JSON.stringify(session));
    this.session.set(session);
  }

  end(): void {
    sessionStorage.removeItem(KEY);
    this.session.set(null);
  }

  private read(): AdminTokenDto | null {
    try {
      const raw = sessionStorage.getItem(KEY);
      return raw ? (JSON.parse(raw) as AdminTokenDto) : null;
    } catch {
      return null;
    }
  }
}
