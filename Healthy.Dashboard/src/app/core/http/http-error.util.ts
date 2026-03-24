import { HttpErrorResponse } from '@angular/common/http';

/** RFC 7807 ProblemDetails shape returned by Healthy APIs. */
export function httpErrorDetail(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    const body = err.error;
    if (body && typeof body === 'object') {
      const detail = (body as { detail?: string }).detail;
      if (detail) {
        return detail;
      }
      const title = (body as { title?: string }).title;
      if (title) {
        return title;
      }
    }
    if (err.status === 0) {
      return 'Network error — check Gateway URL and CORS.';
    }
    if (err.status === 401) {
      return 'Unauthorized — sign in or check your token (Patient API requires receptionist role or above).';
    }
    return err.message || `HTTP ${err.status}`;
  }
  return 'An unexpected error occurred.';
}
