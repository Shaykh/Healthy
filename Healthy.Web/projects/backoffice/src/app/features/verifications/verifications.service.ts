import { Injectable, inject } from '@angular/core';

import {
  Api,
  getEstablishmentForVerification,
  getProfessionalForVerification,
  getVerificationDocument,
  listPendingEstablishmentVerifications,
  listPendingProfessionalVerifications,
  rejectEstablishment,
  rejectProfessional,
  verifyEstablishment,
  verifyProfessional,
  type DocumentLink,
  type EstablishmentVerificationFile,
  type ProfessionalProfile,
  type Verification,
} from '@healthy/shared/api';

/** Nature du sujet d'une vérification. */
export type SubjectKind = 'professional' | 'establishment';

/** Taille de page demandée à chacune des deux files (le volume d'une file de vérification reste faible). */
const QUEUE_PAGE_SIZE = 100;

/**
 * Accès du back-office aux vérifications (US-012) : file fusionnée des professionnels et des établissements, dossier,
 * lien de lecture d'un justificatif (5 minutes, lecture journalisée côté serveur), validation et refus motivé.
 * Surcouche du client d'API généré (`@healthy/shared/api`).
 */
@Injectable({ providedIn: 'root' })
export class VerificationsService {
  private readonly api = inject(Api);

  /** Les deux files fusionnées côté client, de la plus ancienne soumission à la plus récente (sans date : en dernier). */
  async listPending(): Promise<Verification[]> {
    const [professionals, establishments] = await Promise.all([
      this.api.invoke(listPendingProfessionalVerifications, { page: 1, pageSize: QUEUE_PAGE_SIZE }),
      this.api.invoke(listPendingEstablishmentVerifications, { page: 1, pageSize: QUEUE_PAGE_SIZE }),
    ]);
    const time = (v: Verification): number =>
      v.submittedAt ? Date.parse(v.submittedAt) : Number.POSITIVE_INFINITY;
    return [...professionals.items, ...establishments.items].sort((a, b) => time(a) - time(b));
  }

  /** Dossier d'un professionnel. */
  getProfessionalFile(professionalId: string): Promise<ProfessionalProfile> {
    return this.api.invoke(getProfessionalForVerification, { professionalId });
  }

  /** Dossier d'un établissement (informations, justificatifs, sites). */
  getEstablishmentFile(establishmentId: string): Promise<EstablishmentVerificationFile> {
    return this.api.invoke(getEstablishmentForVerification, { establishmentId });
  }

  /** Lien de lecture d'un justificatif (valable 5 minutes). */
  documentLink(documentId: string): Promise<DocumentLink> {
    return this.api.invoke(getVerificationDocument, { documentId });
  }

  /** Valide un dossier (lève aussi une suspension, D10). */
  async verify(kind: SubjectKind, id: string): Promise<void> {
    if (kind === 'professional') {
      await this.api.invoke(verifyProfessional, { professionalId: id });
    } else {
      await this.api.invoke(verifyEstablishment, { establishmentId: id });
    }
  }

  /** Refuse un dossier ; le motif est obligatoire (RG-014). */
  async reject(kind: SubjectKind, id: string, reason: string): Promise<void> {
    const body = { reason: reason.trim() };
    if (kind === 'professional') {
      await this.api.invoke(rejectProfessional, { professionalId: id, body });
    } else {
      await this.api.invoke(rejectEstablishment, { establishmentId: id, body });
    }
  }
}
