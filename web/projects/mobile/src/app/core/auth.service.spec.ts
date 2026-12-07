import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthTokensDto, provideApiConfiguration } from '@daily-trivia/shared';
import { AuthService, deviceTimeZone } from './auth.service';
import { SESSION_STORE, SessionStore } from './session-store';

const API = 'http://api.test';

function tokens(overrides: Partial<AuthTokensDto> = {}): AuthTokensDto {
  return {
    userId: 'u1',
    accessToken: 'access-1',
    accessTokenExpiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
    refreshToken: 'refresh-1',
    refreshTokenExpiresAt: new Date(Date.now() + 60 * 86_400_000).toISOString(),
    ...overrides,
  };
}

class MemoryStore implements SessionStore {
  constructor(public value: AuthTokensDto | null = null) {}
  async load() {
    return this.value;
  }
  async save(session: AuthTokensDto) {
    this.value = session;
  }
  async clear() {
    this.value = null;
  }
}

describe('AuthService', () => {
  let store: MemoryStore;
  let http: HttpTestingController;
  let auth: AuthService;

  function setup(stored: AuthTokensDto | null): void {
    store = new MemoryStore(stored);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApiConfiguration(API),
        { provide: SESSION_STORE, useValue: store },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  }

  afterEach(() => http.verify());

  it('creates a guest with the device time zone on first launch and stores it', async () => {
    setup(null);

    const session = auth.ensureSession();
    await Promise.resolve();
    const request = http.expectOne(`${API}/api/auth/guest`);
    expect(request.request.body).toEqual({ timeZone: deviceTimeZone() });
    request.flush(tokens());

    expect((await session).accessToken).toBe('access-1');
    expect(store.value?.refreshToken).toBe('refresh-1');
  });

  it('reuses a stored session without calling the API', async () => {
    setup(tokens({ accessToken: 'stored' }));

    expect(await auth.accessToken()).toBe('stored');
  });

  it('refreshes an expiring token once, even for parallel callers', async () => {
    setup(tokens({ accessTokenExpiresAt: new Date(Date.now() + 5_000).toISOString() }));

    const first = auth.accessToken();
    const second = auth.accessToken();
    await new Promise((resolve) => setTimeout(resolve));
    const request = http.expectOne(`${API}/api/auth/refresh`);
    expect(request.request.body).toEqual({ refreshToken: 'refresh-1' });
    request.flush(tokens({ accessToken: 'access-2', refreshToken: 'refresh-2' }));

    expect(await first).toBe('access-2');
    expect(await second).toBe('access-2');
    expect(store.value?.refreshToken).toBe('refresh-2');
  });

  it('starts a fresh guest account when the refresh token is rejected', async () => {
    setup(tokens());

    const refreshed = auth.refresh();
    await new Promise((resolve) => setTimeout(resolve));
    http
      .expectOne(`${API}/api/auth/refresh`)
      .flush({ code: 'invalid_refresh_token' }, { status: 401, statusText: 'Unauthorized' });
    await new Promise((resolve) => setTimeout(resolve));
    http.expectOne(`${API}/api/auth/guest`).flush(tokens({ userId: 'u2', accessToken: 'guest-2' }));

    expect((await refreshed).userId).toBe('u2');
    expect(store.value?.accessToken).toBe('guest-2');
  });
});
