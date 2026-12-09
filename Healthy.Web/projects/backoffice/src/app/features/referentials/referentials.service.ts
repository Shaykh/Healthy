import { Injectable, inject } from '@angular/core';

import { Api, listReferentials, upsertReferential, type ReferentialItem } from '@healthy/shared/api';

/** Types de référentiels gérés par le back-office (US-015, D15). */
export type ReferentialKind = 'specialties' | 'professions' | 'communes' | 'neighbourhoods';

/** Liste des types de référentiels, dans l'ordre d'affichage. */
export const REFERENTIAL_KINDS: readonly ReferentialKind[] = ['specialties', 'professions', 'communes', 'neighbourhoods'];

/** Lecture et mise à jour des référentiels de la plateforme. */
@Injectable({ providedIn: 'root' })
export class ReferentialsService {
  private readonly api = inject(Api);

  /** Entrées d'un référentiel, désactivées comprises (le back-office les réactive). */
  list(kind: ReferentialKind): Promise<ReferentialItem[]> {
    return this.api.invoke(listReferentials, { kind, includeInactive: true });
  }

  /** Crée ou modifie une entrée (activation et désactivation comprises). */
  async upsert(kind: ReferentialKind, item: ReferentialItem): Promise<void> {
    await this.api.invoke(upsertReferential, { kind, code: item.code, body: item });
  }
}
