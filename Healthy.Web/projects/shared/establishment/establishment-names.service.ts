import { inject, Injectable, Injector, signal } from '@angular/core';

import { Api, EstablishmentSummary, getMyEstablishments } from '@healthy/shared/api';

/**
 * Noms et statuts des établissements du compte (`getMyEstablishments`, D16) : le claim `establishments` ne porte que des identifiants.
 * En cas d'échec de l'appel, la liste reste vide et le sélecteur retombe sur l'identifiant.
 */
@Injectable({ providedIn: 'root' })
export class EstablishmentNamesService {
  // Résolu à l'appel : un composant qui n'utilise pas les noms (ex. sélecteur sans établissement) ne dépend pas du client HTTP.
  private readonly injector = inject(Injector);
  private readonly items = signal<EstablishmentSummary[]>([]);

  /** Établissements du compte (identifiant, type, nom, statut). */
  readonly summaries = this.items.asReadonly();

  /** (Re)charge la liste depuis l'API. */
  async load(): Promise<void> {
    try {
      this.items.set(await this.injector.get(Api).invoke(getMyEstablishments));
    } catch {
      this.items.set([]);
    }
  }

  /** Nom de l'établissement, ou son identifiant tant que le nom n'est pas connu. */
  nameOf(id: string): string {
    return this.items().find((summary) => summary.id === id)?.name ?? id;
  }
}
