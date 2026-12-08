import { Injectable, signal } from '@angular/core';

/** Clé de `sessionStorage` où l'établissement actif est conservé pour la durée de l'onglet. */
export const ACTIVE_ESTABLISHMENT_STORAGE_KEY = 'healthy.activeEstablishment';

/**
 * Établissement actif de l'utilisateur (contexte d'établissement de la plateforme, D10).
 * L'identifiant est un signal, conservé en `sessionStorage` : il survit à un rechargement de la page mais pas à la
 * fermeture de l'onglet. Le sélecteur d'établissement (`EstablishmentSelectorComponent`, alimenté par le claim `establishments`)
 * et `establishmentInterceptor` s'appuient sur ce service.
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

  /**
   * Aligne l'établissement actif sur les établissements du compte (claim `establishments`, D11) : aucun établissement, aucun
   * choix ; un seul, choisi automatiquement ; plusieurs, le choix mémorisé est conservé s'il en fait partie, sinon effacé
   * (l'utilisateur choisit dans le sélecteur).
   */
  reconcile(memberIds: readonly string[]): void {
    if (memberIds.length === 0) {
      this.clear();
    } else if (memberIds.length === 1) {
      this.set(memberIds[0]);
    } else if (!memberIds.includes(this.current() ?? '')) {
      this.clear();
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
