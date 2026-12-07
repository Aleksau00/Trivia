import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { ApiConfiguration } from '@daily-trivia/shared';
import { catchError, throwError } from 'rxjs';
import { AdminSession } from './admin-session';

/** Adds the admin token to API calls; a 401 ends the session and returns to the sign-in page. */
export const adminAuthInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(AdminSession);
  const router = inject(Router);
  const token = session.token();
  const isApi = request.url.startsWith(inject(ApiConfiguration).rootUrl);
  const authorized = isApi && token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;

  return next(authorized).pipe(
    catchError((error: unknown) => {
      if (isApi && error instanceof HttpErrorResponse && error.status === 401 && !request.url.endsWith('/auth/login')) {
        session.end();
        void router.navigate(['/login'], { queryParams: { expired: 1 } });
      }
      return throwError(() => error);
    }),
  );
};

export const signedInGuard: CanActivateFn = () =>
  inject(AdminSession).isSignedIn() ? true : inject(Router).createUrlTree(['/login']);
