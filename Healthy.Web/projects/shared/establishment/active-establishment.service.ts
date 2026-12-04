import { Injectable, signal } from '@angular/core';

/** Clé de `sessionStorage` où l'établissement actif est conservé pour la durée de l'onglet. */
export const ACTIVE_ESTABLISHMENT_STORAGE_KEY = 'healthy.activeEstablishment';

/**
 * Établissement actif de l'utilisateur (contexte d'établissement de la plateforme, D10).
 * L'identifiant est un signal, conservé en `sessionStorage` : il survit à un rechargement de la page mais pas à la
 * fermeture de l'onglet. Le sélecteur d'établissement (alimenté par le claim `establishments`) arrive à l'itération 11 ;
 * ce service et `establishmentInterceptor` en sont le mécanisme.
 */
@Injectable({ providedIn: 'root' })
export class ActiveEstablishmentService {
  private readonly current = signal<string | null>(this.read());

  /** Identifiant de l'établissement actif, ou `null` si aucun n'est choisi. */
  readonly establishmentId = this.current.asReadonly();

  /** Choisit l'établissement actif ; une valeur vide ou `null` l'efface. */
  set(establishmentId: string | null): void {
    const value = establishmentId?.trim() ? establishmentId.trim() : null;
    this.current.set(value);
    try {
      if (value === null) {
        sessionStorage.removeItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY);
      } else {
        sessionStorage.setItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY, value);
      }
    } catch {
      // Stockage indisponible (mode privé, quota) : l'établissement reste actif pour la durée de la session de l'application.
    }
  }

  /** Efface l'établissement actif. */
  clear(): void {
    this.set(null);
  }

  private read(): string | null {
    try {
      return sessionStorage.getItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY);
    } catch {
      return null;
    }
  }
}
