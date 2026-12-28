import { inject, Injectable } from '@angular/core';

import { AuthService } from '@healthy/shared/auth';

/** Attente maximale du claim attendu après une action qui modifie l'identité (D7). */
export const TOKEN_REFRESH_TIMEOUT_MS = 30_000;
/** Délai entre deux rafraîchissements forcés du jeton. */
export const TOKEN_REFRESH_INTERVAL_MS = 1_000;

/**
 * Rafraîchissement du jeton après une action dont l'effet passe par la synchronisation asynchrone des claims par Staff (D7) :
 * création du profil, création d'un établissement, acceptation d'une invitation. Le jeton est renouvelé de force
 * (`updateToken` forcé) jusqu'à ce que le claim attendu apparaisse, au plus {@link TOKEN_REFRESH_TIMEOUT_MS}.
 */
@Injectable({ providedIn: 'root' })
export class TokenRefreshService {
  private readonly auth = inject(AuthService);

  /**
   * Renouvelle le jeton jusqu'à ce que `isReady` soit vrai pour l'état d'authentification ; retourne `false` au-delà de
   * l'attente bornée (l'appelant affiche alors le message « création en cours »), ou sans attendre si la session est fermée
   * (`AuthService.sessionLost`). Sans Keycloak actif, retourne `true` (aucun claim à attendre).
   */
  async refreshUntil(
    isReady: (auth: AuthService) => boolean,
    timeoutMs = TOKEN_REFRESH_TIMEOUT_MS,
    intervalMs = TOKEN_REFRESH_INTERVAL_MS,
  ): Promise<boolean> {
    if (!this.auth.isKeycloakEnabled()) {
      return true;
    }
    const deadline = Date.now() + timeoutMs;
    for (;;) {
      await this.auth.refreshToken();
      if (isReady(this.auth)) {
        return true;
      }
      if (this.auth.sessionLost() || Date.now() + intervalMs > deadline) {
        return false;
      }
      await new Promise<void>((resolve) => setTimeout(resolve, intervalMs));
    }
  }
}
