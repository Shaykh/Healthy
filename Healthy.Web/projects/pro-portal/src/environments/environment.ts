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
    realm: runtime.keycloak?.realm ?? 'professionals',
    clientId: runtime.keycloak?.clientId ?? 'healthy-pro-web',
  },
  map: {
    tileUrl: runtime.map?.tileUrl || 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
    attribution: runtime.map?.attribution || '© OpenStreetMap contributors',
  },
};
