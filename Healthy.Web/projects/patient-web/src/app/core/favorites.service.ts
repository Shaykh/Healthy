import { inject, Injectable, signal } from '@angular/core';

import { addFavorite, Api, Favorite, listMyFavorites, removeFavorite } from '@healthy/shared/api';

/**
 * Favoris du patient connecté (US-027, RG-028). Les refus du serveur (`patient.favorite_limit_reached`,
 * `patient.favorite_already_exists`, `directory.not_found`) sont relayés à l'appelant, qui les affiche traduits.
 */
@Injectable({ providedIn: 'root' })
export class FavoritesService {
  private readonly api = inject(Api);

  readonly items = signal<Favorite[]>([]);
  /** Vrai une fois la première lecture réussie. */
  readonly loaded = signal(false);

  /** Lit les favoris du patient. */
  async load(): Promise<void> {
    this.items.set(await this.api.invoke(listMyFavorites, {}));
    this.loaded.set(true);
  }

  /** Favori existant pour une cible, s'il y en a un. */
  find(kind: 'professional' | 'establishment', id: string): Favorite | undefined {
    return this.items().find((favorite) => favorite.targetKind === kind && favorite.targetId === id);
  }

  /** Ajoute une cible aux favoris (`Idempotency-Key` : un nouvel essai ne crée pas de doublon). */
  async add(kind: 'professional' | 'establishment', id: string): Promise<void> {
    const created = await this.api.invoke(addFavorite, {
      'Idempotency-Key': crypto.randomUUID(),
      body: { targetKind: kind, targetId: id },
    });
    this.items.update((items) => [...items, created]);
  }

  /** Retire un favori. */
  async remove(favorite: Favorite): Promise<void> {
    await this.api.invoke(removeFavorite, { favoriteId: favorite.id as string });
    this.items.update((items) => items.filter((item) => item.id !== favorite.id));
  }
}
