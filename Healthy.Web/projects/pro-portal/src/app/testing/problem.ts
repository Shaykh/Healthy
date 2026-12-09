import { HttpErrorResponse } from '@angular/common/http';

/** Erreur HTTP portant un problem+json avec un code stable (`<domaine>.<raison>`), pour simuler un refus de l'API. */
export function problem(status: number, code: string, detail?: string): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: { status, code, title: code, detail } });
}
