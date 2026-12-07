import type { AppEnvironment, RuntimeEnvironment } from './environment.model';

const runtime: RuntimeEnvironment = (globalThis as { __env?: RuntimeEnvironment }).__env ?? {};

export const environment: AppEnvironment = {
  production: true,
  /** Vide : les appels d'API utilisent des URL relatives (même origine que l'application). */
  gatewayUrl: runtime.gatewayUrl ?? '',
};
