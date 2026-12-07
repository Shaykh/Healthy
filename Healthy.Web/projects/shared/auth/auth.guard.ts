import { inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';

import { AuthService } from './auth.service';

/**
 * When Keycloak is enabled, requires a session; otherwise allows all routes.
 * If init failed (broker down), allows navigation so the shell can show an error banner.
 */
export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  if (!auth.isKeycloakEnabled()) {
    return true;
  }
  if (auth.initError()) {
    return true;
  }
  if (auth.isLoggedIn()) {
    return true;
  }
  auth.login();
  return false;
};
