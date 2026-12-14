/** Âge minimal d'un compte patient (RG-003). */
export const ADULT_AGE = 18;

/**
 * Vrai si une personne née le `dateOfBirth` (`AAAA-MM-JJ`) a au moins 18 ans à la date `today` (comparaison de chaînes ISO :
 * aucune dérive de fuseau horaire). Le serveur reste l'arbitre (`patient.underage`) ; ce contrôle évite un aller-retour.
 */
export function isAdult(dateOfBirth: string, today: Date = new Date()): boolean {
  const cutoff = new Date(Date.UTC(today.getFullYear() - ADULT_AGE, today.getMonth(), today.getDate()));
  return dateOfBirth <= cutoff.toISOString().slice(0, 10);
}
