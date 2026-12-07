import type { AppEnvironment } from './environment.model';

export const environment: AppEnvironment = {
  production: false,
  /** API Gateway (HTTP) de développement local. */
  gatewayUrl: 'http://localhost:5160',
};
