import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { Favorite, listMyFavorites, removeFavorite } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, T } from '../../../testing/translations';
import { FavoritesComponent } from './favorites.component';

const ITEMS: Favorite[] = [
  { id: 'f-1', targetKind: 'professional', targetId: 'p-1', displayName: 'Dr Awa Kouassi', available: true },
  { id: 'f-2', targetKind: 'establishment', targetId: 'e-1', displayName: 'Clinique du Plateau', available: false },
];

describe('FavoritesComponent (US-027, RG-028)', () => {
  let api: FakeApi;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let stored: Favorite[];

  const open = async (items: Favorite[] = ITEMS, fail = false): Promise<void> => {
    stored = items;
    api = new FakeApi()
      .on(listMyFavorites, () => {
        if (fail) {
          throw problem(500, 'common.internal');
        }
        return stored;
      })
      .on(removeFavorite, (p: { favoriteId: string }) => {
        stored = stored.filter((f) => f.id !== p.favoriteId);
      });
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: 'favorites', component: FavoritesComponent }, { path: 'search', children: [] }]), provideTestTransloco({ en: EN }), provideFakeApi(api), provideFakeNotifications(notifications)],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/favorites');
    screen = new ScreenHarness(harness.fixture);
    await screen.settle();
  };

  it('Given_Favorites_When_Opened_Then_AvailableOnesLinkToTheirRecord', async () => {
    await open();

    const rows = screen.el.querySelectorAll('li.favorites__item');
    expect(rows).toHaveLength(2);
    expect(rows[0].querySelector('a.favorites__link')?.getAttribute('href')).toBe('/directory/professionals/p-1');
    expect(rows[0].textContent).toContain('Dr Awa Kouassi');
    expect(screen.text('.favorites__count')).toContain('2 of 50 favorites');
  });

  it('Given_AnUnavailableFavorite_When_Opened_Then_ItIsGreyedWithTheUnavailableMentionAndHasNoLink', async () => {
    await open();

    const row = screen.el.querySelectorAll('li.favorites__item')[1];
    expect(row.classList).toContain('favorites__item--unavailable');
    expect(row.querySelector('.favorites__unavailable')?.textContent).toContain(T.directory.favorites.unavailable);
    expect(row.querySelector('a.favorites__link')).toBeNull();
    expect(row.querySelector('button.favorites__remove')).not.toBeNull();
  });

  it('Given_AFavorite_When_Removed_Then_ItLeavesTheList', async () => {
    await open();

    await screen.click('li.favorites__item button.favorites__remove');

    expect(api.paramsOf(removeFavorite)).toEqual([{ favoriteId: 'f-1' }]);
    expect(screen.el.querySelectorAll('li.favorites__item')).toHaveLength(1);
    expect(notifications.summaries('success')).toEqual([T.directory.common.favoriteRemoved]);
  });

  it('Given_NoFavorite_When_Opened_Then_TheEmptyStateInvitesToSearch', async () => {
    await open([]);

    expect(screen.text('.favorites__empty')).toContain(T.directory.favorites.empty);
    expect(screen.el.querySelector('a.favorites__search')?.getAttribute('href')).toBe('/search');
  });

  it('Given_AFavoriteThatCannotBeRemoved_When_Removing_Then_TheTranslatedRefusalIsShownAndTheListIsKept', async () => {
    await open();
    api.on(removeFavorite, () => {
      throw problem(404, 'patient.favorite_not_found');
    });

    await screen.click('li.favorites__item button.favorites__remove');

    expect(screen.el.querySelectorAll('li.favorites__item')).toHaveLength(2);
    expect(notifications.summaries('error')[0]).toContain(ERR.patient.favorite_not_found);
    expect(notifications.summaries('success')).toEqual([]);
  });

  it('Given_ASlowRead_When_Opening_Then_ALoadingMentionIsShownFirst', async () => {
    let release: (items: Favorite[]) => void = () => undefined;
    api = new FakeApi().on(listMyFavorites, () => new Promise<Favorite[]>((resolve) => (release = resolve)));
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: 'favorites', component: FavoritesComponent }]), provideTestTransloco({ en: EN }), provideFakeApi(api), provideFakeNotifications(notifications)],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/favorites');
    screen = new ScreenHarness(harness.fixture);
    await screen.settle();

    expect(screen.text('.favorites__loading')).toContain(T.directory.common.loading);
    release([]);
  });

  it('Given_AReadFailure_When_RetryingAfterTheOutage_Then_TheFavoritesAreListed', async () => {
    await open([], true);
    api.on(listMyFavorites, () => ITEMS);

    await screen.click('.favorites__retry');

    expect(screen.el.querySelectorAll('li.favorites__item')).toHaveLength(2);
    expect(screen.el.querySelector('.favorites__error')).toBeNull();
  });

  it('Given_AReadFailure_When_Opened_Then_AVisibleErrorIsShown', async () => {
    await open([], true);

    expect(screen.el.querySelector('.favorites__error')).not.toBeNull();
  });
});
