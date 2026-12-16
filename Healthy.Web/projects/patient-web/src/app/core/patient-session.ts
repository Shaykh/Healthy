import { HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

import { Api, getMyPatientProfile, listMyConsents, PatientProfile } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';

/** Clé du stockage local qui mémorise la dernière date d'annulation de suppression déjà montrée (D10). */
export const DELETION_CANCELLED_SHOWN_KEY = 'hy.patient.deletionCancelledShown';

/** Natures des consentements d'inscription (RG-009). */
const REGISTRATION_KINDS = ['terms_of_use', 'data_processing'];

/**
 * État du compte patient connecté partagé par les écrans : profil (absent avant la fin de l'inscription, `404`) et indicateur
 * `consentsComplete` (RG-009) et `consentsEverGranted` (historique, D4). Il pilote la fin d'inscription (gardes) et le bandeau « suppression annulée » : l'API expose la
 * date de la dernière annulation (`deletionCancelledAt`) ; le client la montre une seule fois, la dernière date montrée étant
 * mémorisée dans le stockage local (décision du point d'arrêt 2).
 */
@Injectable({ providedIn: 'root' })
export class PatientSession {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private loading: Promise<void> | null = null;

  /** Profil lu ; `null` tant que l'inscription n'est pas terminée. */
  readonly profile = signal<PatientProfile | null>(null);
  /** Les deux consentements d'inscription sont accordés (RG-009). */
  readonly consentsComplete = signal(false);
  /**
   * Les deux consentements d'inscription (`terms_of_use`, `data_processing`) ont déjà été accordés un jour, retirés ou non
   * (D4) : seule leur absence de l'historique garde le patient dans la fin d'inscription.
   */
  readonly consentsEverGranted = signal(false);
  /** Vrai une fois la première lecture terminée (réussie ou non). */
  readonly loaded = signal(false);
  /** Message traduit d'une lecture en échec (hors `404`), `null` sinon. */
  readonly loadError = signal<string | null>(null);
  /** Date d'annulation d'une suppression à annoncer (bandeau), `null` si rien à montrer. */
  readonly cancelledAt = signal<string | null>(null);

  readonly registered = computed(() => this.profile() !== null);
  /** Inscription terminée : profil créé et consentements d'inscription accordés au moins une fois (D4). */
  readonly complete = computed(() => this.registered() && this.consentsEverGranted());
  /** Consentement retiré après l'inscription : le compte reste accessible, mais seule la recherche est possible (RG-009). */
  readonly consentsWithdrawn = computed(() => this.complete() && !this.consentsComplete());

  /** Lit l'état une seule fois (les gardes de routes l'appellent à chaque navigation). */
  ensureLoaded(): Promise<void> {
    this.loading ??= this.refresh();
    return this.loading;
  }

  /** Relit le profil, puis l'état des consentements si le profil existe. */
  async refresh(): Promise<void> {
    this.loadError.set(null);
    try {
      this.profile.set(await this.api.invoke(getMyPatientProfile));
      this.announceCancellation();
      const consents = await this.api.invoke(listMyConsents, {});
      this.consentsComplete.set(consents.consentsComplete === true);
      const kinds = new Set((consents.items ?? []).map((item) => item.kind));
      this.consentsEverGranted.set(consents.consentsComplete === true || REGISTRATION_KINDS.every((kind) => kinds.has(kind)));
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 404) {
        this.profile.set(null);
        this.consentsComplete.set(false);
        this.consentsEverGranted.set(false);
      } else {
        this.loadError.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      this.loaded.set(true);
    }
  }

  /** Remplace le profil après une écriture. */
  setProfile(profile: PatientProfile): void {
    this.profile.set(profile);
  }

  /** Masque le bandeau « suppression annulée ». */
  dismissCancelled(): void {
    this.cancelledAt.set(null);
  }

  /** Annonce l'annulation une seule fois par date (la date montrée est mémorisée). */
  private announceCancellation(): void {
    const at = this.profile()?.deletionCancelledAt;
    if (at && localStorage.getItem(DELETION_CANCELLED_SHOWN_KEY) !== at) {
      localStorage.setItem(DELETION_CANCELLED_SHOWN_KEY, at);
      this.cancelledAt.set(at);
    }
  }
}
