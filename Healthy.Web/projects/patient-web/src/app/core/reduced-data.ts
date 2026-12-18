import { Injectable, signal } from '@angular/core';

/** Clé du stockage local du choix « données réduites ». */
export const REDUCED_DATA_KEY = 'hy.patient.reducedData';

/**
 * Mode « données réduites » (D10, D12) : liste seule, champs réduits (`fields`), carte désactivée (aucune tuile chargée). Le
 * choix de la visiteuse est mémorisé ; sans choix, l'économiseur de données du navigateur (`saveData`) l'active.
 */
@Injectable({ providedIn: 'root' })
export class ReducedData {
  readonly enabled = signal(ReducedData.initial());

  /** Active ou désactive le mode et mémorise le choix. */
  set(value: boolean): void {
    localStorage.setItem(REDUCED_DATA_KEY, String(value));
    this.enabled.set(value);
  }

  private static initial(): boolean {
    const stored = localStorage.getItem(REDUCED_DATA_KEY);
    if (stored === 'true' || stored === 'false') {
      return stored === 'true';
    }
    return (navigator as Navigator & { connection?: { saveData?: boolean } }).connection?.saveData === true;
  }
}
