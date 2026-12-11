import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import {
  adminSearchEstablishments,
  adminSearchProfessionals,
  Api,
  getEstablishmentForVerification,
  getProfessionalForVerification,
  suspendEstablishment,
  suspendProfessional,
  type SuspensionInput,
} from '@healthy/shared/api';
import { VerificationsService, type SubjectKind } from '../verifications/verifications.service';

/** Sujet trouvé par la recherche : un professionnel ou un établissement suspendable. */
export interface SuspensionTarget {
  kind: SubjectKind;
  id: string;
  name: string;
  /** Adresse e-mail (professionnels trouvés par la recherche de l'administrateur). */
  email?: string;
  /** Statut réel du compte (`draft`, `pending`, `verified`, `published`, `suspended`…). */
  status: string;
}

/** Nombre minimal de caractères d'une recherche par nom ou e-mail (borne de `q` dans le contrat). */
export const MIN_SEARCH_LENGTH = 2;

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Suspension et levée de suspension d'un professionnel ou d'un établissement (US-014, RG-015). */
@Injectable({ providedIn: 'root' })
export class SuspensionsService {
  private readonly api = inject(Api);
  private readonly verifications = inject(VerificationsService);

  /**
   * Recherche par identifiant (dossier chargé directement) ou par nom, et par e-mail pour un professionnel (routes de recherche de l'administrateur,
   * quel que soit le statut du compte : RCT-12-20). Moins de {@link MIN_SEARCH_LENGTH} caractères : aucun appel.
   * Un identifiant inconnu (`404`) ne donne aucun résultat ; toute autre erreur est propagée.
   */
  async find(kind: SubjectKind, query: string): Promise<SuspensionTarget[]> {
    const text = query.trim();
    if (!text) {
      return [];
    }
    if (UUID.test(text)) {
      return this.findById(kind, text);
    }
    if (text.length < MIN_SEARCH_LENGTH) {
      return [];
    }
    if (kind === 'professional') {
      const found = await this.api.invoke(adminSearchProfessionals, { q: text });
      return found.map((p) => ({
        kind,
        id: p.id,
        name: `${p.firstName} ${p.lastName}`.trim() || p.email,
        email: p.email,
        status: p.verificationStatus,
      }));
    }
    const found = await this.api.invoke(adminSearchEstablishments, { q: text });
    return found.map((e) => ({ kind, id: e.id, name: e.name, status: e.status }));
  }

  /** Suspend un sujet ; motif obligatoire, `until` et option d'annulation facultatifs. */
  async suspend(kind: SubjectKind, id: string, body: SuspensionInput): Promise<void> {
    if (kind === 'professional') {
      await this.api.invoke(suspendProfessional, { professionalId: id, body });
    } else {
      await this.api.invoke(suspendEstablishment, { establishmentId: id, body });
    }
  }

  /** Lève la suspension : le dossier repasse à `verified` (D10). */
  lift(kind: SubjectKind, id: string): Promise<void> {
    return this.verifications.verify(kind, id);
  }

  private async findById(kind: SubjectKind, id: string): Promise<SuspensionTarget[]> {
    try {
      if (kind === 'professional') {
        const p = await this.api.invoke(getProfessionalForVerification, { professionalId: id });
        const name = `${p.firstName ?? ''} ${p.lastName ?? ''}`.trim();
        return [{ kind, id, name, status: p.verificationStatus ?? 'draft' }];
      }
      const file = await this.api.invoke(getEstablishmentForVerification, { establishmentId: id });
      return [{ kind, id, name: file.establishment.name ?? '', status: file.establishment.status ?? 'draft' }];
    } catch (err) {
      if ((err as Partial<HttpErrorResponse>)?.status === 404) {
        return [];
      }
      throw err;
    }
  }
}
