import { HttpErrorResponse } from '@angular/common/http';

/**
 * Erreur HTTP portant un problem+json avec un code stable (`<domaine>.<raison>`), pour simuler un refus de l'API ;
 * `extensions` ajoute des membres au problème (par exemple `missingDocuments`).
 */
export function problem(status: number, code: string, detail?: string, extensions: Record<string, unknown> = {}): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: { status, code, title: code, detail, ...extensions } });
}
