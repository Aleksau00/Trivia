import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideApiConfiguration } from '@daily-trivia/shared';
import { adminAuthInterceptor } from './core/admin-auth';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withFetch(), withInterceptors([adminAuthInterceptor])),
    // Phase 1 runs the admin app locally next to the API.
    provideApiConfiguration('http://localhost:5080'),
  ],
};
