/** Keycloak OIDC (public client + PKCE). See docker/keycloak/realm-healthy.json */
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
