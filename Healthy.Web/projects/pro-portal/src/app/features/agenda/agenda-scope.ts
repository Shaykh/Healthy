import { computed, inject, Injectable } from '@angular/core';

import { AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, ESTABLISHMENT_ADMIN_ROLE, ESTABLISHMENT_PRACTITIONER_ROLE } from '@healthy/shared/establishment';

/** Rôles de l'agenda dans le claim `establishments` (HEALTHY-Securite § 3 et 4). */
const SECRETARY = 'secretary';
const RECEPTION = 'reception';
const REPLACEMENT = 'replacement';

/**
 * Droits de l'utilisateur sur l'agenda de l'établissement actif (POL-153 lecture, POL-154 gestion, D7), déduits de ses rôles :
 * le praticien et le remplaçant ne voient que leur agenda (`ownOnly`) ; le secrétariat, l'accueil et l'administrateur choisissent
 * le praticien ; l'accueil lit sans gérer. Le serveur reste l'autorité (403 `appointment.agenda_not_allowed`) : ces règles
 * ne font que masquer ce que l'utilisateur ne pourrait pas faire. Sans Keycloak (développement), l'utilisateur est administrateur.
 */
@Injectable({ providedIn: 'root' })
export class AgendaScope {
  private readonly auth = inject(AuthService);
  private readonly active = inject(ActiveEstablishmentService);

  readonly roles = computed<readonly string[]>(() => {
    if (!this.auth.isKeycloakEnabled()) {
      return [ESTABLISHMENT_ADMIN_ROLE];
    }
    const id = this.active.establishmentId();
    return this.auth.establishments().find((m) => m.id === id)?.roles ?? [];
  });

  private readonly has = (...wanted: string[]): boolean => this.roles().some((role) => wanted.includes(role));

  /** Lecture de l'agenda (POL-153). */
  readonly canRead = computed(() => this.has(ESTABLISHMENT_PRACTITIONER_ROLE, REPLACEMENT, SECRETARY, RECEPTION, ESTABLISHMENT_ADMIN_ROLE));
  /** Gestion des plages et des blocages (POL-154) : l'accueil et le remplaçant n'ont pas ces actions. */
  readonly canManage = computed(() => this.has(ESTABLISHMENT_PRACTITIONER_ROLE, SECRETARY, ESTABLISHMENT_ADMIN_ROLE));
  /** Annulation d'un rendez-vous par l'établissement (POL-152, D9) : l'administrateur n'annule pas. */
  readonly canCancel = computed(
    () => !this.auth.isKeycloakEnabled() || this.has(ESTABLISHMENT_PRACTITIONER_ROLE, REPLACEMENT, SECRETARY, RECEPTION),
  );
  /** Praticien ou remplaçant sans rôle de secrétariat, d'accueil ou d'administration : son agenda seulement. */
  readonly ownOnly = computed(() => this.has(ESTABLISHMENT_PRACTITIONER_ROLE, REPLACEMENT) && !this.has(SECRETARY, RECEPTION, ESTABLISHMENT_ADMIN_ROLE));
  /** Identifiant du praticien connecté (claim `professional_id`). */
  readonly ownProfessionalId = computed(() => this.auth.professionalId());
}
