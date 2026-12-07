/**
 * Types de la configuration. Fichier distinct de `environment.ts` : la configuration `development` remplace `environment.ts`
 * par `environment.development.ts` (fileReplacements), qui ne peut donc pas importer ses types depuis `./environment`.
 */

/** Configuration de l'application (le squelette n'appelle aucune API : seule l'URL de la Gateway est exposée). */
export interface AppEnvironment {
  production: boolean;
  gatewayUrl: string;
}

/** Valeurs d'exécution optionnelles lues dans `window.__env` (fichier `env.js`, chargé par index.html). */
export interface RuntimeEnvironment {
  gatewayUrl?: string;
}
