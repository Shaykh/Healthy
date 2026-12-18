/**
 * Types de la configuration. Fichier distinct de `environment.ts` : la configuration `development` remplace `environment.ts`
 * par `environment.development.ts` (fileReplacements), qui ne peut donc pas importer ses types depuis `./environment`.
 */

/** Keycloak OIDC (client public + PKCE). Voir docker/keycloak/realm-professionals.json */
export interface KeycloakEnvironmentConfig {
  /** Faux : aucune initialisation Keycloak, les API sont appelées sans jeton Bearer (si les services l'autorisent). */
  enabled: boolean;
  /** URL de base de Keycloak (sans barre oblique finale), par exemple http://localhost:8080. */
  url: string;
  realm: string;
  clientId: string;
}

/** Carte des sites (Leaflet, D12) : tuiles et attribution fournies à l'exécution. */
export interface MapEnvironmentConfig {
  tileUrl: string;
  attribution: string;
}

/** Configuration de l'application : URL de la Gateway et connexion Keycloak (D11). */
export interface AppEnvironment {
  production: boolean;
  gatewayUrl: string;
  keycloak: KeycloakEnvironmentConfig;
  map: MapEnvironmentConfig;
}

/** Valeurs d'exécution optionnelles lues dans `window.__env` (fichier `env.js`, chargé par index.html). */
export interface RuntimeEnvironment {
  gatewayUrl?: string;
  keycloak?: Partial<KeycloakEnvironmentConfig>;
  map?: Partial<MapEnvironmentConfig>;
}
