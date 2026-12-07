import type { AppEnvironment } from './environment.model';

export const environment: AppEnvironment = {
  production: false,
  /** API Gateway (HTTP) de développement local. */
  gatewayUrl: 'http://localhost:5160',
  /**
   * Mettre `enabled: false` si Keycloak ne tourne pas (`docker compose up -d`).
   * Realm et client : docker/keycloak/realm-patients.json, client `healthy-patient-web` (public, PKCE), redirection `http://localhost:4201/*`.
   */
  keycloak: {
    enabled: true,
    url: 'http://localhost:8080',
    realm: 'patients',
    clientId: 'healthy-patient-web',
  },
};
