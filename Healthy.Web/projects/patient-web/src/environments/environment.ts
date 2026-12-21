import type { AppEnvironment, RuntimeEnvironment } from './environment.model';

const runtime: RuntimeEnvironment = (globalThis as { __env?: RuntimeEnvironment }).__env ?? {};

export const environment: AppEnvironment = {
  production: true,
  /** Vide : les appels d'API utilisent des URL relatives (même origine que l'application). */
  gatewayUrl: runtime.gatewayUrl ?? '',
  /** Keycloak désactivé par défaut : `env.js` du déploiement l'active (`window.__env.keycloak`). */
  keycloak: {
    enabled: runtime.keycloak?.enabled ?? false,
    url: runtime.keycloak?.url ?? '',
    realm: runtime.keycloak?.realm ?? 'patients',
    clientId: runtime.keycloak?.clientId ?? 'healthy-patient-web',
  },
  directory: {
    tileUrl: runtime.directory?.tileUrl || 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
    attribution: runtime.directory?.attribution || '© OpenStreetMap contributors',
    directionsUrl: runtime.directory?.directionsUrl || 'https://www.openstreetmap.org/directions?to={lat}%2C{lon}',
    publicBaseUrl: runtime.directory?.publicBaseUrl || globalThis.location?.origin || '',
  },
};
