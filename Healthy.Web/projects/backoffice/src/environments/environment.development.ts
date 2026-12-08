import type { AppEnvironment } from './environment.model';

export const environment: AppEnvironment = {
  production: false,
  /** API Gateway (HTTP) — see repo README for HTTPS port 7011. */
  gatewayUrl: 'http://localhost:5160',
  /**
   * Set `enabled: false` if Keycloak is not running (`docker compose up -d`).
   * Realm/client: docker/keycloak/realm-professionals.json — client `healthy-backoffice` (public, PKCE).
   */
  keycloak: {
    enabled: true,
    url: 'http://localhost:8080',
    realm: 'professionals',
    clientId: 'healthy-backoffice',
  },
};
