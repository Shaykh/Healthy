import { HttpErrorResponse } from '@angular/common/http';

/**
 * Extension d'un problem+json (par exemple `conflicts` ou `appointments`) : tableau vide si l'erreur n'est pas HTTP ou si
 * l'extension manque. Une opération à réponse `204` est lue en texte par le client généré : le corps arrive alors en chaîne
 * JSON et est décodé ici (ANO-13-003).
 */
export function problemExtension<T>(err: unknown, name: string): T[] {
  if (!(err instanceof HttpErrorResponse)) {
    return [];
  }
  let body: unknown = err.error;
  if (typeof body === 'string') {
    try {
      body = JSON.parse(body);
    } catch {
      return [];
    }
  }
  const value = (body as Record<string, unknown> | null)?.[name];
  return Array.isArray(value) ? (value as T[]) : [];
}
