import type { AppEnvironment, RuntimeEnvironment } from './environment.model';

/**
 * Configuration d'exécution injectée par `env.js` (chargé par index.html) : dans l'image Docker, le fichier est généré au
 * démarrage du conteneur depuis les variables DASHBOARD_*. Absent ou vide, les valeurs par défaut ci-dessous s'appliquent.
 */
const runtime: RuntimeEnvironment = (globalThis as { __env?: RuntimeEnvironment }).__env ?? {};

export const environment: AppEnvironment = {
  production: true,
  /** When empty, API calls use relative URLs (same origin as the SPA). */
  gatewayUrl: runtime.gatewayUrl ?? '',
  keycloak: {
    enabled: runtime.keycloak?.enabled ?? false,
    url: runtime.keycloak?.url ?? '',
    realm: runtime.keycloak?.realm ?? 'professionals',
    clientId: runtime.keycloak?.clientId ?? 'healthy-backoffice',
  },
};
