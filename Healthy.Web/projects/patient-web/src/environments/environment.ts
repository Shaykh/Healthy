/** Configuration de l'application (le squelette n'appelle aucune API : seule l'URL de la Gateway est exposée). */
export interface AppEnvironment {
  production: boolean;
  gatewayUrl: string;
}

/** Valeurs d'exécution optionnelles lues dans `window.__env` (fichier `env.js`, chargé par index.html). */
export interface RuntimeEnvironment {
  gatewayUrl?: string;
}

const runtime: RuntimeEnvironment = (globalThis as { __env?: RuntimeEnvironment }).__env ?? {};

export const environment: AppEnvironment = {
  production: true,
  /** Vide : les appels d'API utilisent des URL relatives (même origine que l'application). */
  gatewayUrl: runtime.gatewayUrl ?? '',
};
