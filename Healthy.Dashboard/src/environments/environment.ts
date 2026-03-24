import type { AppEnvironment } from './environment.model';

export const environment: AppEnvironment = {
  production: true,
  /** When empty, API calls use relative URLs (same origin as the SPA). */
  gatewayUrl: '',
  keycloak: {
    enabled: false,
    url: '',
    realm: 'healthy',
    clientId: 'healthy-api',
  },
};
