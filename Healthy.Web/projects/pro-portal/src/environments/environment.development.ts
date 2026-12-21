import type { AppEnvironment } from './environment.model';

export const environment: AppEnvironment = {
  production: false,
  /** API Gateway (HTTP) de développement local. */
  gatewayUrl: 'http://localhost:5160',
  /**
   * Mettre `enabled: false` si Keycloak ne tourne pas (`docker compose up -d`).
   * Realm et client : docker/keycloak/realm-professionals.json, client `healthy-pro-web` (public, PKCE), redirection `http://localhost:4202/*`.
   */
  keycloak: {
    enabled: true,
    url: 'http://localhost:8080',
    realm: 'professionals',
    clientId: 'healthy-pro-web',
  },
  map: {
    tileUrl: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
    attribution: '© OpenStreetMap contributors',
  },
};
