import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';

import { ActiveEstablishmentService } from './active-establishment.service';

/** Rôle d'administration d'un établissement dans le claim `establishments` (RG-016). */
export const ESTABLISHMENT_ADMIN_ROLE = 'establishment_admin';

/** Rôle de praticien d'un établissement dans le claim `establishments` (POL-141, US-011). */
export const ESTABLISHMENT_PRACTITIONER_ROLE = 'practitioner';

/** Indique si l'utilisateur porte l'un des rôles donnés dans l'établissement `establishmentId`. */
export function hasEstablishmentRole(
  memberships: readonly EstablishmentMembership[],
  establishmentId: string | null,
  roles: readonly string[],
): boolean {
  return memberships.some((m) => m.id === establishmentId && m.roles.some((role) => roles.includes(role)));
}

/**
 * Garde paramétrable des écrans réservés à certains rôles de l'établissement actif (REV-12-002, D16).
 * Sans Keycloak (développement), la garde laisse passer ; sinon l'utilisateur sans l'un des rôles est renvoyé vers « Mon établissement ».
 */
export function establishmentRoleGuard(roles: readonly string[]): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    if (!auth.isKeycloakEnabled()) {
      return true;
    }
    const activeId = inject(ActiveEstablishmentService).establishmentId();
    return hasEstablishmentRole(auth.establishments(), activeId, roles) || inject(Router).createUrlTree(['/establishment']);
  };
}
