import { inject } from '@angular/core';

import { AuthService } from '@healthy/shared/auth';

import { ActiveEstablishmentService } from './active-establishment.service';

/**
 * Initialise le contexte d'établissement à partir du claim `establishments` du jeton (D11), une fois Keycloak initialisé.
 * Sans Keycloak (développement sans fournisseur d'identité), aucun claim n'existe : l'établissement déjà choisi est conservé.
 * À appeler après `AuthService.initKeycloak()` ; sans argument, les services sont
 * injectés (contexte d'injection requis) ; après un `await`, les passer explicitement (le contexte d'injection est perdu).
 */
export function initEstablishmentContext(
  auth: AuthService = inject(AuthService),
  active: ActiveEstablishmentService = inject(ActiveEstablishmentService),
): void {
  if (auth.isKeycloakEnabled()) {
    active.reconcile(auth.establishments().map((membership) => membership.id));
  }
}
