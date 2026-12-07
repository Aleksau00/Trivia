import { HttpErrorResponse } from '@angular/common/http';

/** The machine-readable `code` of an API problem response, e.g. "daily_finished". */
export function problemCode(error: unknown): string | undefined {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    const code = (error.error as { code?: unknown }).code;
    return typeof code === 'string' ? code : undefined;
  }
  return undefined;
}

/** True when the API could not be reached at all (server down, no network). */
export function isUnreachable(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 0;
}
