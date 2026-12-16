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

/**
 * Codes génériques produits par les fabriques d'erreurs sans code explicite : le message traduit est un libellé de
 * catégorie et le message métier utile est dans `detail` (REV-09-001). Les codes spécifiques, `auth.*`,
 * `common.route_not_found`, `common.method_not_allowed` et `common.internal` n'en font pas partie.
 */
const GENERIC_CODES: ReadonlySet<string> = new Set([
  'common.validation',
  'common.conflict',
  'common.duplicate',
  'common.invalid_operation',
  'common.forbidden',
  'common.unauthenticated',
]);

/**
 * Pièces manquantes (RG-010) : l'extension `missingDocuments` d'un `staff.missing_document` porte leurs codes, traduits par
 * `documentKinds.<code>` (le code brut si la clé manque). Le `detail` anglais du serveur n'est jamais affiché.
 * Retourne `null` si l'extension est absente ou vide.
 */
function missingDocumentsMessage(body: unknown, transloco: Pick<TranslocoService, 'translate'>): string | null {
  const { missingDocuments } = body as { missingDocuments?: unknown };
  if (!Array.isArray(missingDocuments)) {
    return null;
  }
  const labels = missingDocuments
    .filter((kind): kind is string => typeof kind === 'string' && kind.length > 0)
    .map((kind) => {
      const key = `documentKinds.${kind}`;
      const label = transloco.translate(key);
      return label && label !== key ? label : kind;
    });
  return labels.length > 0 ? transloco.translate('httpError.missingDocuments', { documents: labels.join(', ') }) : null;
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
 * Corps d'erreur exploitable : une opération à réponse vide (`204`) est lue en texte par le client généré
 * (`responseType: 'text'`), si bien que son problem+json arrive en chaîne JSON ; il est alors décodé (ANO-13-003).
 * Un texte qui n'est pas un objet JSON est ignoré.
 */
function problemBody(error: unknown): unknown {
  if (typeof error !== 'string') {
    return error;
  }
  try {
    const parsed: unknown = JSON.parse(error);
    return parsed && typeof parsed === 'object' ? parsed : null;
  } catch {
    return null;
  }
}

/**
 * Message traduit d'un code d'erreur stable (extension `code` du problem+json, format C11) : clé `errors.<code>`
 * (`auth.unauthenticated` donne `errors.auth.unauthenticated`). Retourne `null` si le code est absent ou si la clé n'existe pas.
 */
function codeMessage(body: unknown, transloco: Pick<TranslocoService, 'translate'>): string | null {
  if (!body || typeof body !== 'object') {
    return null;
  }
  const { code } = body as { code?: unknown };
  if (typeof code !== 'string' || code.length === 0) {
    return null;
  }
  const key = `errors.${code}`;
  const message = transloco.translate(key);
  // Transloco renvoie la clé elle-même quand elle n'existe pas dans la langue active.
  return message && message !== key ? message : null;
}

/**
 * Message affichable pour une erreur HTTP (ProblemDetails RFC 7807 renvoyé par les API Healthy).
 * Si le problème porte un code stable (`code`) dont la clé `errors.<code>` existe, le message principal en est la traduction
 * (pour un code générique, le `detail` métier puis les messages de champ de `errors` suivent) ; sinon le message principal est traduit (Transloco) selon le statut HTTP,
 * puis le `detail` et les messages de champ renvoyés par l'API suivent tels quels, dans leur langue (D8).
 * Pour un statut sans message dédié, le `title` est ajouté.
 */
export function httpErrorDetail(err: unknown, transloco: Pick<TranslocoService, 'translate'>): string {
  if (!(err instanceof HttpErrorResponse)) {
    return transloco.translate('httpError.unexpected');
  }
  const body = problemBody(err.error);
  const byCode = codeMessage(body, transloco);
  if (byCode !== null) {
    const { code, detail, errors } = body as { code: string; detail?: unknown; errors?: unknown };
    // Les codes génériques des fabriques d'erreurs ne disent rien de la cause : le `detail` métier suit le message traduit.
    const businessDetail = GENERIC_CODES.has(code) && typeof detail === 'string' && detail.length > 0 ? [detail] : [];
    const missing = missingDocumentsMessage(body, transloco);
    return [byCode, ...businessDetail, ...(missing ? [missing] : []), ...fieldErrorMessages(errors)].join(' ');
  }
  const key = statusMessageKey(err.status);
  const parts = [transloco.translate(key, { status: err.status })];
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
