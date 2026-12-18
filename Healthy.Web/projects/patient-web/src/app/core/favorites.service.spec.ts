import { TestBed } from '@angular/core/testing';

import { addFavorite, Favorite, listMyFavorites, removeFavorite } from '@healthy/shared/api';

import { problem } from '../testing/problem';
import { FakeApi, provideFakeApi } from '../testing/fake-api';
import { FavoritesService } from './favorites.service';

const doctor: Favorite = { id: 'f-1', targetKind: 'professional', targetId: 'p-1', displayName: 'Dr Kouassi', available: true };

describe('FavoritesService', () => {
  let api: FakeApi;
  let stored: Favorite[];

  beforeEach(() => {
    stored = [doctor];
    api = new FakeApi()
      .on(listMyFavorites, () => stored)
      .on(addFavorite, (params: { body: { targetId: string; targetKind: string } }) => {
        const created: Favorite = { id: 'f-2', targetKind: params.body.targetKind, targetId: params.body.targetId, displayName: 'Cabinet', available: true };
        stored = [...stored, created];
        return created;
      })
      .on(removeFavorite, (params: { favoriteId: string }) => {
        stored = stored.filter((f) => f.id !== params.favoriteId);
      });
    TestBed.configureTestingModule({ providers: [provideFakeApi(api)] });
  });

  it('Given_Favorites_When_Loaded_Then_TheyAreListedAndFoundByTarget', async () => {
    const service = TestBed.inject(FavoritesService);

    await service.load();

    expect(service.loaded()).toBe(true);
    expect(service.items()).toEqual([doctor]);
    expect(service.find('professional', 'p-1')).toEqual(doctor);
    expect(service.find('establishment', 'p-1')).toBeUndefined();
  });

  it('Given_ATarget_When_Added_Then_ItIsCreatedWithAnIdempotencyKeyAndListed', async () => {
    const service = TestBed.inject(FavoritesService);
    await service.load();

    await service.add('establishment', 'e-1');

    const [call] = api.paramsOf(addFavorite) as { 'Idempotency-Key': string; body: unknown }[];
    expect(call.body).toEqual({ targetKind: 'establishment', targetId: 'e-1' });
    expect(call['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(service.find('establishment', 'e-1')?.id).toBe('f-2');
  });

  it('Given_TheLimitReached_When_Adding_Then_TheProblemIsRaisedAndTheListIsUnchanged', async () => {
    api.on(addFavorite, () => {
      throw problem(409, 'patient.favorite_limit_reached');
    });
    const service = TestBed.inject(FavoritesService);
    await service.load();

    await expect(service.add('professional', 'p-9')).rejects.toMatchObject({ status: 409 });
    expect(service.items()).toEqual([doctor]);
  });

  it('Given_AFavorite_When_Removed_Then_ItDisappears', async () => {
    const service = TestBed.inject(FavoritesService);
    await service.load();

    await service.remove(doctor);

    expect(service.items()).toEqual([]);
    expect(api.paramsOf(removeFavorite)).toEqual([{ favoriteId: 'f-1' }]);
  });
});
