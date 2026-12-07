import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { AuthService } from '@healthy/shared/auth';
import type { PolicyName } from './policies';

/**
 * Enforces the same role sets as backend authorization policies
 * (Healthy.Shared.Infrastructure.Authorization).
 * When Keycloak is disabled, allows access (dev without IdP).
 * When Keycloak init failed, redirects home (roles unknown; shell still shows the error banner).
 */
export function policyGuard(policy: PolicyName): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);

    if (!auth.isKeycloakEnabled()) {
      return true;
    }
    // Cannot evaluate roles without a working IdP; do not allow policy-protected routes.
    if (auth.initError()) {
      return router.createUrlTree(['/']);
    }
    if (!auth.isLoggedIn()) {
      auth.login();
      return false;
    }
    if (auth.satisfiesPolicy(policy)) {
      return true;
    }
    return router.createUrlTree(['/', 'access-denied'], {
      queryParams: { policy },
    });
  };
}
