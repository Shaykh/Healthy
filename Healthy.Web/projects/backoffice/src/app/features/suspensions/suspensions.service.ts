import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import {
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
  /** Statut connu (`pending` pour un résultat issu de la file des vérifications). */
  status: string;
}

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Suspension et levée de suspension d'un professionnel ou d'un établissement (US-014, RG-015). */
@Injectable({ providedIn: 'root' })
export class SuspensionsService {
  private readonly api = inject(Api);
  private readonly verifications = inject(VerificationsService);

  /**
   * Recherche par identifiant (dossier chargé directement) ou par nom (file des vérifications en attente).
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
    const needle = text.toLowerCase();
    const queue = await this.verifications.listPending();
    return queue
      .filter((v) => v.subjectKind === kind && (v.displayName ?? '').toLowerCase().includes(needle))
      .map((v) => ({ kind, id: v.subjectId ?? '', name: v.displayName ?? '', status: 'pending' }));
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
