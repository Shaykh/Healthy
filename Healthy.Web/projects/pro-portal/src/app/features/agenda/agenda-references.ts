import { computed, inject, Injectable, signal } from '@angular/core';

import { Api, getAgendaResources } from '@healthy/shared/api';

/** Site actif de l'établissement (nom pour l'affichage). */
export interface SiteRef {
  id: string;
  name: string;
}

/** Praticien actif de l'établissement : un praticien ne reçoit que lui-même (POL-153). */
export interface PractitionerRef {
  id: string;
  name: string;
}

/** Acte d'un praticien de l'établissement. */
export interface ActRef {
  id: string;
  professionalId: string;
  label: string;
  durationMinutes: number;
  onlineBooking: boolean;
}

/** Référentiels de l'agenda après mappage de la réponse de `getAgendaResources` (POL-153). */
export interface AgendaResources {
  sites: SiteRef[];
  practitioners: PractitionerRef[];
  acts: ActRef[];
}

/**
 * Référentiels des écrans de l'agenda : sites actifs, praticiens actifs et actes de l'établissement actif, lus par la **seule**
 * route dédiée `getAgendaResources` (décision du 22/12/2026 : `listSites`, `listMembers` et `listActs` sont réservées à
 * l'administrateur ou au praticien et ne servent pas ces écrans). `fetchResources` est le point d'accès unique à l'API.
 * Un échec de lecture est signalé par `available` à `false` ; les écrans l'expliquent.
 */
@Injectable({ providedIn: 'root' })
export class AgendaReferences {
  private readonly api = inject(Api);

  readonly sites = signal<SiteRef[]>([]);
  readonly practitioners = signal<PractitionerRef[]>([]);
  readonly acts = signal<ActRef[]>([]);
  /** `false` quand les référentiels n'ont pas pu être lus. */
  readonly available = signal(true);

  /** Noms des sites par identifiant, pour `app-ui-agenda-day`. */
  readonly siteNames = computed(() => Object.fromEntries(this.sites().map((s) => [s.id, s.name])));
  readonly practitionerNames = computed(() => Object.fromEntries(this.practitioners().map((p) => [p.id, p.name])));

  /** (Re)charge les référentiels de l'établissement `id` ; vides quand aucun établissement n'est actif. */
  async load(id: string | null): Promise<void> {
    if (id === null) {
      this.sites.set([]);
      this.practitioners.set([]);
      this.acts.set([]);
      return;
    }
    try {
      const resources = await this.fetchResources(id);
      this.sites.set(resources.sites);
      this.practitioners.set(resources.practitioners);
      this.acts.set(resources.acts);
      this.available.set(true);
    } catch {
      this.sites.set([]);
      this.practitioners.set([]);
      this.acts.set([]);
      this.available.set(false);
    }
  }

  /** Accès isolé à l'API : `getAgendaResources` (sites actifs, praticiens actifs et actes déjà filtrés par le serveur selon le rôle). */
  protected async fetchResources(establishmentId: string): Promise<AgendaResources> {
    const resources = await this.api.invoke(getAgendaResources, { 'X-Establishment-Id': establishmentId });
    return {
      sites: resources.sites.map((s) => ({ id: s.id, name: s.name })),
      practitioners: resources.practitioners.map((p) => ({ id: p.professionalId, name: p.displayName })),
      acts: resources.acts,
    };
  }
}
