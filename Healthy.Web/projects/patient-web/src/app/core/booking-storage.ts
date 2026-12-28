import { RETURN_URL_KEY } from './registration.guard';

/** Préfixe des clés d'intention de réservation gardées dans `sessionStorage` (voir `IntentKeys`). */
export const INTENT_PREFIX = 'hy.patient.intent.';

/**
 * Efface ce qu'une réservation interrompue a laissé dans `sessionStorage` (créneau, acte, patient, adresse de retour) : appelé à la
 * fin de la session et pour un visiteur sans session.
 */
export function clearBookingStorage(): void {
  for (const key of Object.keys(sessionStorage)) {
    if (key.startsWith(INTENT_PREFIX) || key === RETURN_URL_KEY) {
      sessionStorage.removeItem(key);
    }
  }
}
