import type { Provider } from '@angular/core';
import { AUTH_CONFIG, AUTH_POLICY_ROLES } from '@healthy/shared/auth';

import { environment } from '../../../environments/environment';
import { POLICY_REQUIRED_ROLES } from './policies';

/**
 * Authentification du back-office : configuration Keycloak lue dans `environment` (alimenté par `env.js`) et rôles de
 * chaque politique. L'objet `environment` est fourni tel quel : ses valeurs sont relues à chaque appel (D2).
 */
export function provideBackofficeAuth(): Provider[] {
  return [
    { provide: AUTH_CONFIG, useFactory: () => environment.keycloak },
    { provide: AUTH_POLICY_ROLES, useValue: POLICY_REQUIRED_ROLES },
  ];
}
