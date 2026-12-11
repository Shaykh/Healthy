import { EstablishmentMembership } from '@healthy/shared/auth';

/** Rôles d'établissement qui relèvent d'un professionnel de santé ou de l'administration de l'établissement. */
const CLINICAL_OR_ADMIN_ROLES: ReadonlySet<string> = new Set(['practitioner', 'replacement', 'establishment_admin']);

/**
 * Vrai si le compte a au moins une appartenance et qu'aucune ne porte un rôle de soignant ou d'administrateur
 * (`practitioner`, `replacement`, `establishment_admin`) : secrétaire, accueil ou facturation seulement (RCT-12-17, RG-010).
 */
export function isNonClinicalOnly(memberships: readonly EstablishmentMembership[]): boolean {
  return memberships.length > 0 && memberships.every((m) => !m.roles.some((role) => CLINICAL_OR_ADMIN_ROLES.has(role)));
}
