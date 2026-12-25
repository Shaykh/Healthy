import { inject, Injectable, signal } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

import { Api, listMyDependents, PatientProfile } from '@healthy/shared/api';

import { PatientSession } from './patient-session';
import { orEmpty } from './text';

/** Personne pour qui le compte agit : soi ou un proche à charge (RG-043). */
export interface Person {
  id: string;
  name: string;
  self: boolean;
  /** Peut modifier la fiche : le titulaire pour lui-même, un représentant légal pour un proche. */
  legalRepresentative: boolean;
}

const fullName = (profile: PatientProfile): string => `${orEmpty(profile.firstName)} ${orEmpty(profile.lastName)}`.trim();

/** Soi et ses proches, avec leurs noms d'affichage : choix du patient, filtre et regroupement des rendez-vous. */
@Injectable({ providedIn: 'root' })
export class BookingPeople {
  private readonly api = inject(Api);
  private readonly session = inject(PatientSession);
  private readonly transloco = inject(TranslocoService);

  readonly people = signal<Person[]>([]);

  /** Proche à ouvrir à l’arrivée sur « Mes proches » (mémoire seulement : jamais dans l’adresse ni le stockage). */
  focusDependentId: string | null = null;

  /** Personne choisie pour un créneau, gardée en mémoire le temps d'aller corriger ce qui bloquait la réservation. */
  chosen: { slotId: string; patientId: string } | null = null;

  /** Relit soi et les proches ; sans profil (inscription non terminée), la liste est vide. */
  async load(): Promise<void> {
    await this.session.ensureLoaded();
    const self = this.session.profile();
    if (!self?.id) {
      this.people.set([]);
      return;
    }
    const dependents = await this.api.invoke(listMyDependents);
    this.people.set([
      { id: self.id, name: fullName(self), self: true, legalRepresentative: true },
      ...dependents.map((d) => ({ id: d.id as string, name: fullName(d), self: false, legalRepresentative: d.legalRepresentative === true })),
    ]);
  }

  /** Nom affiché d'une personne : « Moi » pour soi, chaîne vide si inconnue. */
  label(id: string | undefined): string {
    const person = this.people().find((p) => p.id === id);
    if (!person) {
      return '';
    }
    return person.self ? this.transloco.translate('appointments.me') : person.name;
  }
}
