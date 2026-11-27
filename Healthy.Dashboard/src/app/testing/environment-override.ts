import { environment } from '../../environments/environment';
import type { AppEnvironment } from '../../environments/environment.model';

/**
 * Remplace temporairement des valeurs de `environment` (objet mutable importé par le code applicatif).
 * Retourne la fonction de restauration, à appeler dans `afterEach`.
 */
export function overrideEnvironment(patch: {
  gatewayUrl?: string;
  keycloak?: Partial<AppEnvironment['keycloak']>;
}): () => void {
  const savedGatewayUrl = environment.gatewayUrl;
  const savedKeycloak = { ...environment.keycloak };
  if (patch.gatewayUrl !== undefined) {
    environment.gatewayUrl = patch.gatewayUrl;
  }
  if (patch.keycloak) {
    Object.assign(environment.keycloak, patch.keycloak);
  }
  return () => {
    environment.gatewayUrl = savedGatewayUrl;
    Object.assign(environment.keycloak, savedKeycloak);
  };
}
