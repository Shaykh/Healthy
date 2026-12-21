import { inject, Injectable, signal } from '@angular/core';

import { Api, listReferentials, ReferentialItem } from '@healthy/shared/api';

export type ReferentialKind = 'specialties' | 'communes' | 'neighbourhoods';

/**
 * Référentiels publics de l'annuaire (spécialités, communes, quartiers) : libellés des codes renvoyés par la recherche et listes
 * des filtres. Lus une seule fois ; un échec laisse les listes vides (les codes sont alors affichés tels quels).
 */
@Injectable({ providedIn: 'root' })
export class DirectoryReferentials {
  private readonly api = inject(Api);
  private loading: Promise<void> | null = null;

  readonly specialties = signal<ReferentialItem[]>([]);
  readonly communes = signal<ReferentialItem[]>([]);
  readonly neighbourhoods = signal<ReferentialItem[]>([]);

  /** Lit les trois référentiels (une seule fois). */
  load(): Promise<void> {
    this.loading ??= this.read();
    return this.loading;
  }

  /** Libellé d'un code ; le code lui-même s'il est inconnu, vide s'il est absent. */
  label(kind: ReferentialKind, code: string | undefined): string {
    if (!code) {
      return '';
    }
    return this[kind]().find((item) => item.code === code)?.label ?? code;
  }

  /** Quartiers d'une commune (`parentCode`). */
  neighbourhoodsOf(commune: string): ReferentialItem[] {
    return commune ? this.neighbourhoods().filter((item) => item.parentCode === commune) : [];
  }

  private async read(): Promise<void> {
    const read = async (kind: ReferentialKind, target: ReturnType<typeof signal<ReferentialItem[]>>): Promise<void> => {
      try {
        target.set(await this.api.invoke(listReferentials, { kind }));
      } catch {
        target.set([]);
      }
    };
    await Promise.all([read('specialties', this.specialties), read('communes', this.communes), read('neighbourhoods', this.neighbourhoods)]);
  }
}
