import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { ApiConfiguration } from '@daily-trivia/shared';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { AuthService, SKIP_AUTH } from './auth.service';

/**
 * Adds the player's access token to API calls. If the API still answers 401 (e.g. the token was signed
 * with a key the server no longer has), it refreshes once and retries.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const rootUrl = inject(ApiConfiguration).rootUrl;
  if (request.context.get(SKIP_AUTH) || !request.url.startsWith(rootUrl)) {
    return next(request);
  }

  const auth = inject(AuthService);
  return from(auth.accessToken()).pipe(
    switchMap((token) => next(withToken(request, token))),
    catchError((error: unknown) =>
      error instanceof HttpErrorResponse && error.status === 401
        ? from(auth.refresh()).pipe(switchMap((session) => next(withToken(request, session.accessToken))))
        : throwError(() => error),
    ),
  );
};

function withToken(request: HttpRequest<unknown>, token: string): HttpRequest<unknown> {
  return request.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
}
