import { HttpErrorResponse } from '@angular/common/http';
import { Injectable } from '@angular/core';

import { problemCode } from '@healthy/shared/http';

import { INTENT_PREFIX as PREFIX } from './booking-storage';

/**
 * `Idempotency-Key` d'une intention (réserver, déplacer, s'inscrire) : la même clé est rendue tant que l'intention ne change pas et
 * que son issue est inconnue (coupure réseau, erreur serveur, demande en cours, session expirée, trop de demandes), y compris après un
 * rechargement de la page. Elle est
 * renouvelée après un succès ou un refus définitif : le serveur conserve la réponse d'une clé, refus compris, et la rejouerait.
 */
@Injectable({ providedIn: 'root' })
export class IntentKeys {
  /** Clé de l'intention `intent` du domaine `scope`. */
  keyFor(scope: string, intent: object): string {
    const fingerprint = JSON.stringify(intent);
    const stored = this.read(scope);
    if (stored?.fingerprint === fingerprint) {
      return stored.key;
    }
    const key = crypto.randomUUID();
    sessionStorage.setItem(PREFIX + scope, JSON.stringify({ fingerprint, key }));
    return key;
  }

  /** Clôt l'intention : sans `error` (succès) ou après un refus définitif, la clé est oubliée. */
  settle(scope: string, error?: unknown): void {
    if (error === undefined || isFinalRefusal(error)) {
      sessionStorage.removeItem(PREFIX + scope);
    }
  }

  private read(scope: string): { fingerprint: string; key: string } | null {
    try {
      return JSON.parse(sessionStorage.getItem(PREFIX + scope) ?? 'null') as { fingerprint: string; key: string } | null;
    } catch {
      return null;
    }
  }
}

/** Réponses `4xx` qui ne disent rien de l'issue d'une première demande : session expirée, débit dépassé. */
const UNDECIDED = [401, 429];

/** Refus définitif : réponse `4xx`, hors `401`, `429` et « demande encore en cours ». */
export function isFinalRefusal(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status >= 400 && error.status < 500 && !UNDECIDED.includes(error.status) && problemCode(error) !== 'idempotency.in_progress';
}
