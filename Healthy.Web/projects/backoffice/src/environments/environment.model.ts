/** Keycloak OIDC (public client + PKCE). See docker/keycloak/realm-professionals.json */
export interface KeycloakEnvironmentConfig {
  /** When false, no Keycloak init; API calls work without Bearer (if backends allow). */
  enabled: boolean;
  /** Keycloak base URL (no trailing slash), e.g. http://localhost:8080 */
  url: string;
  realm: string;
  clientId: string;
}

export interface AppEnvironment {
  production: boolean;
  gatewayUrl: string;
  keycloak: KeycloakEnvironmentConfig;
}

/** Valeurs d'exécution optionnelles lues dans `window.__env` (fichier `env.js`). */
export interface RuntimeEnvironment {
  gatewayUrl?: string;
  keycloak?: Partial<KeycloakEnvironmentConfig>;
}
