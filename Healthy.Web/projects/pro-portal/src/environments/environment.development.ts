import type { AppEnvironment } from './environment';

export const environment: AppEnvironment = {
  production: false,
  /** API Gateway (HTTP) de développement local. */
  gatewayUrl: 'http://localhost:5160',
};
