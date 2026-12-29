import { InjectionToken } from '@angular/core';

/** Horloge et temporisation des écrans qui suivent un délai (compte à rebours, relectures) : remplacée dans les tests. */
export interface Ticker {
  /** Temps écoulé en millisecondes depuis un instant quelconque, insensible aux réglages de l'horloge de l'appareil. */
  now(): number;
  /** Exécute `action` après `milliseconds` ; la fonction rendue annule. */
  later(milliseconds: number, action: () => void): () => void;
}

export const TICKER = new InjectionToken<Ticker>('hy.patient.ticker', {
  providedIn: 'root',
  factory: () => ({
    now: () => performance.now(),
    later: (milliseconds, action) => {
      const handle = setTimeout(action, milliseconds);
      return () => clearTimeout(handle);
    },
  }),
});
