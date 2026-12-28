import { Injectable, inject } from '@angular/core';

import {
  Api,
  supportChangePatientPhone,
  supportGetAccount,
  supportGetEstablishments,
  supportListPatientAppointments,
  supportSearchAccounts,
  supportSearchProfessionals,
  type EstablishmentSummary,
  type PagedSupportAppointments,
  type PatientProfile,
  type PatientSummary,
  type SupportPatientAccount,
  type SupportProfessionalAccount,
} from '@healthy/shared/api';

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

  /** Comptes patients dont le téléphone E.164 est exactement celui saisi (RG-019) ; liste vide si aucun. */
  async searchPatients(phone: string): Promise<PatientSummary[]> {
    return (await this.api.invoke(supportSearchAccounts, { phone: phone.trim() })).items;
  }

  /** Fiche administrative d'un compte patient (téléphone masqué ; la consultation est journalisée côté serveur). */
  getPatientAccount(patientId: string): Promise<SupportPatientAccount> {
    return this.api.invoke(supportGetAccount, { patientId });
  }

  /** Rendez-vous d'un compte patient, sans acte ni motif (US-016, D16 ; consultation journalisée côté serveur). */
  getPatientAppointments(patientId: string, page: number): Promise<PagedSupportAppointments> {
    return this.api.invoke(supportListPatientAppointments, { patientId, page, pageSize: 20 });
  }

  /** Changement de numéro d'un compte patient (US-018) ; `identityCheck` consigne les éléments d'identité vérifiés (motif d'audit). */
  changePatientPhone(patientId: string, newPhone: string, identityCheck: string): Promise<PatientProfile> {
    return this.api.invoke(supportChangePatientPhone, { patientId, body: { newPhone: newPhone.trim(), identityCheck: identityCheck.trim() } });
  }
}
