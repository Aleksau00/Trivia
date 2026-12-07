import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideApiConfiguration } from '@daily-trivia/shared';
import { firstValueFrom } from 'rxjs';
import { adminAuthInterceptor } from './admin-auth';
import { AdminSession } from './admin-session';

const API = 'http://api.test';

describe('adminAuthInterceptor', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let session: AdminSession;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([adminAuthInterceptor])),
        provideHttpClientTesting(),
        provideApiConfiguration(API),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
    session = TestBed.inject(AdminSession);
    session.start({ accessToken: 'admin-token', expiresAt: new Date(Date.now() + 60_000).toISOString() });
  });

  afterEach(() => http.verify());

  it('adds the admin token to API calls only', async () => {
    const api = firstValueFrom(client.get(`${API}/api/admin/stats`));
    const other = firstValueFrom(client.get('https://example.com/x'));

    const apiRequest = http.expectOne(`${API}/api/admin/stats`);
    const otherRequest = http.expectOne('https://example.com/x');
    expect(apiRequest.request.headers.get('Authorization')).toBe('Bearer admin-token');
    expect(otherRequest.request.headers.has('Authorization')).toBe(false);
    apiRequest.flush({});
    otherRequest.flush({});
    await Promise.all([api, other]);
  });

  it('ends the session and returns to sign-in on a 401', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const response = firstValueFrom(client.get(`${API}/api/admin/stats`));

    http.expectOne(`${API}/api/admin/stats`).flush(null, { status: 401, statusText: 'Unauthorized' });

    await expect(response).rejects.toMatchObject({ status: 401 });
    expect(session.isSignedIn()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { expired: 1 } });
  });

  it('leaves a failed sign-in to the sign-in page', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
    const response = firstValueFrom(client.post(`${API}/api/admin/auth/login`, {}));

    http.expectOne(`${API}/api/admin/auth/login`).flush(null, { status: 401, statusText: 'Unauthorized' });

    await expect(response).rejects.toMatchObject({ status: 401 });
    expect(navigate).not.toHaveBeenCalled();
  });
});
