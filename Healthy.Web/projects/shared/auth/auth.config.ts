import { InjectionToken } from '@angular/core';

/** Configuration Keycloak OIDC (client public + PKCE) d'une application. */
export interface AuthConfig {
  /** Faux : aucune initialisation Keycloak, les API sont appelées sans jeton Bearer (si les services l'autorisent). */
  enabled: boolean;
  /** URL de base de Keycloak (sans barre oblique finale), par exemple `http://localhost:8080`. */
  url: string;
  realm: string;
  clientId: string;
}

/**
 * Jeton d'injection de la configuration d'authentification, fourni par chaque application.
 * L'objet est relu à chaque appel : une application peut le fournir depuis un objet modifiable (`environment`).
 */
export const AUTH_CONFIG = new InjectionToken<AuthConfig>('AUTH_CONFIG');

/**
 * Jeton optionnel : rôles qui satisfont chaque politique (OU), fourni par l'application qui a des politiques
 * (le back-office). Sans lui, `AuthService.satisfiesPolicy` refuse toute politique quand Keycloak est actif.
 */
export const AUTH_POLICY_ROLES = new InjectionToken<Readonly<Record<string, readonly string[]>>>(
  'AUTH_POLICY_ROLES',
);
