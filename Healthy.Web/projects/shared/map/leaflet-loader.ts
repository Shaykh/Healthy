// La déclaration ambiante n'est pas un module : seule la référence triple barre la rend visible au compilateur de la bibliothèque.
// eslint-disable-next-line @typescript-eslint/triple-slash-reference
/// <reference path="./leaflet.d.ts" />
import { Injectable } from '@angular/core';

/** API de Leaflet utilisée par la carte (le module complet y est conforme). */
export type LeafletApi = typeof import('leaflet');

/**
 * API de Leaflet tirée du module chargé : Leaflet 1.9 est un module UMD (CommonJS) ; une fois empaqueté pour la production,
 * l'import dynamique n'en expose que l'export `default`, alors que les exports nommés existent en développement et en test.
 */
export function leafletFrom(module: LeafletApi | { default: LeafletApi }): LeafletApi {
  return 'default' in module && typeof module.default?.map === 'function' ? module.default : (module as LeafletApi);
}

/**
 * Charge Leaflet à la demande (import dynamique) : la bibliothèque n'est téléchargée que si une carte est réellement affichée,
 * jamais en mode « données réduites ». Isolé pour être remplacé dans les tests.
 */
@Injectable({ providedIn: 'root' })
export class LeafletLoader {
  load(): Promise<LeafletApi> {
    return import('leaflet').then((module) => leafletFrom(module as LeafletApi | { default: LeafletApi }));
  }
}
