import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApiConfiguration } from '@daily-trivia/shared';
import { routes } from './app.routes';
import { AdminSession } from './core/admin-session';

describe('Admin routes', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApiConfiguration('http://api.test'),
      ],
    });
  });

  it('sends a signed-out admin to the sign-in page', async () => {
    const harness = await RouterTestingHarness.create('/questions');

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(harness.routeNativeElement?.querySelector('input[type="password"]')).not.toBeNull();
  });

  it('opens the dashboard for a signed-in admin', async () => {
    TestBed.inject(AdminSession).start({
      accessToken: 'token',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });

    await RouterTestingHarness.create('/');

    expect(TestBed.inject(Router).url).toBe('/dashboard');
  });

  it('treats an expired token as signed out', async () => {
    TestBed.inject(AdminSession).start({ accessToken: 'token', expiresAt: new Date(Date.now() - 1).toISOString() });

    await RouterTestingHarness.create('/review');

    expect(TestBed.inject(Router).url).toBe('/login');
  });
});
