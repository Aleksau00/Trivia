import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideApiConfiguration } from '@daily-trivia/shared';
import { firstValueFrom } from 'rxjs';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

const API = 'http://api.test';

describe('authInterceptor', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  const auth = {
    accessToken: vi.fn(async () => 'token-1'),
    refresh: vi.fn(async () => ({ accessToken: 'token-2' })),
  };

  beforeEach(() => {
    auth.accessToken.mockClear();
    auth.refresh.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideApiConfiguration(API),
        { provide: AuthService, useValue: auth },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
  });

  afterEach(() => http.verify());

  const tick = () => new Promise((resolve) => setTimeout(resolve));

  it('adds the bearer token to API calls', async () => {
    const response = firstValueFrom(client.get(`${API}/api/me`));
    await tick();

    const request = http.expectOne(`${API}/api/me`);
    expect(request.request.headers.get('Authorization')).toBe('Bearer token-1');
    request.flush({ ok: true });
    await response;
  });

  it('refreshes once and retries when the API answers 401', async () => {
    const response = firstValueFrom(client.get(`${API}/api/me`));
    await tick();
    http.expectOne(`${API}/api/me`).flush(null, { status: 401, statusText: 'Unauthorized' });
    await tick();

    const retry = http.expectOne(`${API}/api/me`);
    expect(retry.request.headers.get('Authorization')).toBe('Bearer token-2');
    retry.flush({ ok: true });

    expect(await response).toEqual({ ok: true });
    expect(auth.refresh).toHaveBeenCalledTimes(1);
  });

  it('leaves other hosts alone', async () => {
    const response = firstValueFrom(client.get('https://example.com/data'));

    const request = http.expectOne('https://example.com/data');
    expect(request.request.headers.has('Authorization')).toBe(false);
    request.flush({});
    await response;
    expect(auth.accessToken).not.toHaveBeenCalled();
  });
});
