/**
 * Types de la configuration. Fichier distinct de `environment.ts` : la configuration `development` remplace `environment.ts`
 * par `environment.development.ts` (fileReplacements), qui ne peut donc pas importer ses types depuis `./environment`.
 */

/** Keycloak OIDC (client public + PKCE). Voir docker/keycloak/realm-patients.json */
export interface KeycloakEnvironmentConfig {
  /** Faux : aucune initialisation Keycloak, les API sont appelées sans jeton Bearer (si les services l'autorisent). */
  enabled: boolean;
  /** URL de base de Keycloak (sans barre oblique finale), par exemple http://localhost:8080. */
  url: string;
  realm: string;
  clientId: string;
}

/** Annuaire : tuiles de carte, itinéraire et lien de partage (D11, D12) ; jamais de clé dans le code. */
export interface DirectoryEnvironmentConfig {
  /** Modèle d'URL des tuiles (`{z}/{x}/{y}`) ; OpenStreetMap en développement et en recette. */
  tileUrl: string;
  /** Attribution affichée sur la carte. */
  attribution: string;
  /** Modèle de lien d'itinéraire en ligne (`{lat}`, `{lon}`), utilisé hors mobile. */
  directionsUrl: string;
  /** URL de base du web patient pour les liens de partage (`HEALTHY_PATIENT_WEB_BASE_URL`) ; vide : l'origine de la page. */
  publicBaseUrl: string;
}

/** Configuration de l'application : URL de la Gateway, connexion Keycloak (D11) et annuaire. */
export interface AppEnvironment {
  production: boolean;
  gatewayUrl: string;
  keycloak: KeycloakEnvironmentConfig;
  directory: DirectoryEnvironmentConfig;
}

/** Valeurs d'exécution optionnelles lues dans `window.__env` (fichier `env.js`, chargé par index.html). */
export interface RuntimeEnvironment {
  gatewayUrl?: string;
  keycloak?: Partial<KeycloakEnvironmentConfig>;
  directory?: Partial<DirectoryEnvironmentConfig>;
}
