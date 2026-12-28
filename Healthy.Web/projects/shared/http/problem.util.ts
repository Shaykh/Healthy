import { HttpErrorResponse } from '@angular/common/http';

/**
 * Corps d'un problem+json : objet déjà lu, ou chaîne JSON (une opération à réponse `204` est lue en texte par le client généré,
 * ANO-13-003). `null` si l'erreur n'est pas HTTP ou si le corps est inexploitable.
 */
function bodyOf(err: unknown): Record<string, unknown> | null {
  if (!(err instanceof HttpErrorResponse)) {
    return null;
  }
  let body: unknown = err.error;
  if (typeof body === 'string') {
    try {
      body = JSON.parse(body);
    } catch {
      return null;
    }
  }
  return body as Record<string, unknown> | null;
}

/** Extension d'un problem+json (par exemple `alternatives` ou `appointments`) : tableau vide si elle manque. */
export function problemExtension<T>(err: unknown, name: string): T[] {
  const value = bodyOf(err)?.[name];
  return Array.isArray(value) ? (value as T[]) : [];
}

/** Code stable (`<domaine>.<raison>`) d'un problem+json, `null` si absent. */
export function problemCode(err: unknown): string | null {
  const code = bodyOf(err)?.['code'];
  return typeof code === 'string' ? code : null;
}
