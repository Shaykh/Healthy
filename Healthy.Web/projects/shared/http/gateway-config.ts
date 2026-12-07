import { InjectionToken } from '@angular/core';

/**
 * Configuration de la Gateway fournie par chaque application (`environment` et `env.js`).
 * `gatewayUrl` vide : les appels d'API utilisent des URL relatives (même origine que l'application).
 * L'objet peut être modifié après coup (valeurs relues à chaque requête).
 */
export interface GatewayConfig {
  gatewayUrl: string;
}

/** Jeton d'injection de la configuration de la Gateway, fourni par l'application. */
export const GATEWAY_CONFIG = new InjectionToken<GatewayConfig>('GATEWAY_CONFIG');

/** URL absolue : schéma `http://` ou `https://` (insensible à la casse) ; `httpfoo/bar` reste un chemin relatif (AN-07-02). */
export const ABSOLUTE_HTTP_URL = /^https?:\/\//i;
