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
  /** Tuiles OpenStreetMap (développement et recette seulement, D12) ; liens construits sur l'origine de la page. */
  directory: {
    tileUrl: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
    attribution: '© OpenStreetMap contributors',
    directionsUrl: 'https://www.openstreetmap.org/directions?to={lat}%2C{lon}',
    publicBaseUrl: 'http://localhost:4201',
  },
};
