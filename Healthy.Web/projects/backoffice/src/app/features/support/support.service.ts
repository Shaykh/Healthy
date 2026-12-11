import { Injectable, inject } from '@angular/core';

import { Api, supportGetEstablishments, supportSearchProfessionals, type EstablishmentSummary, type SupportProfessionalAccount } from '@healthy/shared/api';

/** Assistance : recherche d'un compte professionnel par e-mail (US-016 partielle, RG-019 ; consultation journalisée côté serveur) et noms des établissements de ses appartenances (RCT-12-21). */
@Injectable({ providedIn: 'root' })
export class SupportService {
  private readonly api = inject(Api);

  /** Comptes correspondant à l'e-mail ; liste vide si aucun. */
  searchProfessionals(email: string): Promise<SupportProfessionalAccount[]> {
    return this.api.invoke(supportSearchProfessionals, { email: email.trim() });
  }

  /**
   * Nom, type et statut des établissements demandés (Directory, une seule requête pour tous les identifiants distincts) ; liste vide, sans appel, si aucun
   * identifiant. Un identifiant inconnu est simplement absent de la réponse.
   */
  async getEstablishments(ids: readonly string[]): Promise<EstablishmentSummary[]> {
    const distinct = [...new Set(ids)];
    if (distinct.length === 0) {
      return [];
    }
    return this.api.invoke(supportGetEstablishments, { ids: distinct });
  }
}
