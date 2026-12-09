import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { AuthService } from '@healthy/shared/auth';

import { ActiveEstablishmentService } from './active-establishment.service';

/** Rôle d'administration d'un établissement dans le claim `establishments` (RG-016). */
export const ESTABLISHMENT_ADMIN_ROLE = 'establishment_admin';

/**
 * Garde des écrans réservés à l'`establishment_admin` de l'établissement actif (membres, actes, paramètres, D16).
 * Sans Keycloak (développement), la garde laisse passer ; sinon l'utilisateur sans ce rôle est renvoyé vers « Mon établissement ».
 */
export const establishmentAdminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  if (!auth.isKeycloakEnabled()) {
    return true;
  }
  const activeId = inject(ActiveEstablishmentService).establishmentId();
  const isAdmin = auth.establishments().some((m) => m.id === activeId && m.roles.includes(ESTABLISHMENT_ADMIN_ROLE));
  return isAdmin || inject(Router).createUrlTree(['/establishment']);
};
