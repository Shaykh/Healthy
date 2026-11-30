import { HttpErrorResponse } from '@angular/common/http';
import { TranslocoService } from '@jsverse/transloco';

/** Aplatit le dictionnaire `errors` d'un ProblemDetails de validation (`{ Champ: ['message', ...] }`) en une liste de messages. */
function fieldErrorMessages(errors: unknown): string[] {
  if (!errors || typeof errors !== 'object') {
    return [];
  }
  return Object.values(errors as Record<string, unknown>)
    .flatMap((messages) => (Array.isArray(messages) ? messages : [messages]))
    .filter((message): message is string => typeof message === 'string' && message.length > 0);
}

/** Clé Transloco (groupe `httpError`) du message principal, choisie selon le statut HTTP. */
function statusMessageKey(status: number): string {
  switch (status) {
    case 0:
      return 'httpError.network';
    case 400:
    case 422:
      return 'httpError.validation';
    case 401:
      return 'httpError.unauthorized';
    case 403:
      return 'httpError.forbidden';
    case 404:
      return 'httpError.notFound';
    case 409:
      return 'httpError.conflict';
    case 429:
      return 'httpError.tooManyRequests';
    default:
      return status >= 500 ? 'httpError.server' : 'httpError.generic';
  }
}

/**
 * Message affichable pour une erreur HTTP (ProblemDetails RFC 7807 renvoyé par les API Healthy).
 * Le message principal est traduit (Transloco) selon le statut HTTP ; le `detail` et les messages de champ (`errors`)
 * renvoyés par l'API suivent tels quels, dans leur langue (D8). Pour un statut sans message dédié, le `title` est ajouté.
 */
export function httpErrorDetail(err: unknown, transloco: Pick<TranslocoService, 'translate'>): string {
  if (!(err instanceof HttpErrorResponse)) {
    return transloco.translate('httpError.unexpected');
  }
  const key = statusMessageKey(err.status);
  const parts = [transloco.translate(key, { status: err.status })];
  const body = err.error;
  if (body && typeof body === 'object') {
    const { detail, title, errors } = body as { detail?: unknown; title?: unknown; errors?: unknown };
    const apiMessages = [detail, ...fieldErrorMessages(errors)].filter(
      (message): message is string => typeof message === 'string' && message.length > 0,
    );
    if (apiMessages.length === 0 && key === 'httpError.generic' && typeof title === 'string' && title) {
      apiMessages.push(title);
    }
    parts.push(...apiMessages);
  }
  return parts.join(' ');
}
