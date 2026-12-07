import { HttpContext, HttpContextToken, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Api, AuthTokensDto, createGuest, refreshTokens } from '@daily-trivia/shared';
import { SESSION_STORE } from './session-store';

/** Marks requests that must not carry (or wait for) an access token, such as the auth calls themselves. */
export const SKIP_AUTH = new HttpContextToken<boolean>(() => false);

/** Refresh this long before the access token actually expires, to absorb clock drift and slow networks. */
const EXPIRY_MARGIN_MS = 30_000;

/** The device's IANA time zone, which defines the player's "day" (PRD FR-Z1). */
export function deviceTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
}

/**
 * Guest-first sessions (PRD FR-A1, FR-A6): the first launch silently creates a guest account; afterwards the
 * short-lived access token is refreshed with the rotating refresh token whenever it is about to expire.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(Api);
  private readonly store = inject(SESSION_STORE);

  private session: AuthTokensDto | null = null;
  private loading: Promise<AuthTokensDto> | null = null;
  private refreshing: Promise<AuthTokensDto> | null = null;

  /** Returns the current session, loading it from storage or creating a guest account on first launch. */
  ensureSession(): Promise<AuthTokensDto> {
    if (this.session) {
      return Promise.resolve(this.session);
    }
    this.loading ??= this.loadOrCreate().finally(() => (this.loading = null));
    return this.loading;
  }

  /** A valid access token, refreshed first if it is about to expire. */
  async accessToken(): Promise<string> {
    const session = await this.ensureSession();
    const expiresAt = Date.parse(session.accessTokenExpiresAt);
    if (expiresAt - EXPIRY_MARGIN_MS > Date.now()) {
      return session.accessToken;
    }
    return (await this.refresh()).accessToken;
  }

  /**
   * Swaps the refresh token for a new pair. Concurrent callers share one request, because the server
   * rotates refresh tokens and a second parallel refresh would replay the old one.
   */
  refresh(): Promise<AuthTokensDto> {
    this.refreshing ??= this.doRefresh().finally(() => (this.refreshing = null));
    return this.refreshing;
  }

  private async loadOrCreate(): Promise<AuthTokensDto> {
    const stored = await this.store.load();
    if (stored && Date.parse(stored.refreshTokenExpiresAt) > Date.now()) {
      this.session = stored;
      return stored;
    }
    return this.createGuest();
  }

  private async doRefresh(): Promise<AuthTokensDto> {
    const current = await this.ensureSession();
    try {
      const next = await this.api.invoke(
        refreshTokens,
        { body: { refreshToken: current.refreshToken } },
        new HttpContext().set(SKIP_AUTH, true),
      );
      return await this.remember(next);
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 401) {
        // The session is gone for good (expired, or revoked after a replay). A guest has no other way back in,
        // so start a fresh guest account rather than leaving the app stuck.
        await this.store.clear();
        this.session = null;
        return this.createGuest();
      }
      throw error;
    }
  }

  private async createGuest(): Promise<AuthTokensDto> {
    const session = await this.api.invoke(
      createGuest,
      { body: { timeZone: deviceTimeZone() } },
      new HttpContext().set(SKIP_AUTH, true),
    );
    return this.remember(session);
  }

  private async remember(session: AuthTokensDto): Promise<AuthTokensDto> {
    this.session = session;
    await this.store.save(session);
    return session;
  }
}
