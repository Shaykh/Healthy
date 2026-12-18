import { InjectionToken } from '@angular/core';

/** Configuration des tuiles de carte, lue de la configuration d'exécution des applications (D12) : jamais de clé dans le code. */
export interface MapConfig {
  /** Modèle d'URL des tuiles (`{z}/{x}/{y}`). */
  tileUrl: string;
  /** Mention d'attribution affichée sur la carte (obligatoire pour OpenStreetMap). */
  attribution: string;
}

/** Valeurs de développement et de recette : tuiles OpenStreetMap ; le fournisseur de production reste à choisir (itération 20). */
export const DEFAULT_MAP_CONFIG: MapConfig = {
  tileUrl: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
  attribution: '© OpenStreetMap contributors',
};

export const MAP_CONFIG = new InjectionToken<MapConfig>('MAP_CONFIG', {
  providedIn: 'root',
  factory: () => DEFAULT_MAP_CONFIG,
});
