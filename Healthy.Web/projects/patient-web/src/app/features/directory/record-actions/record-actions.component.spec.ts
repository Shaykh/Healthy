import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import type { Mock } from 'vitest';

import { addFavorite, Favorite, listMyFavorites, removeFavorite } from '@healthy/shared/api';
import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FavoritesService } from '../../../core/favorites.service';
import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, T } from '../../../testing/translations';
import { DIRECTORY_CONFIG } from '../directory-config';
import { RecordActionsComponent } from './record-actions.component';

@Component({ imports: [RecordActionsComponent], template: `<hy-record-actions kind="professional" recordId="p-1" />` })
class HostComponent {}

describe('RecordActionsComponent (US-026, US-027, RG-028)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<HostComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let login: Mock<(path?: string) => void>;
  let writeText: ReturnType<typeof vi.fn>;
  let stored: Favorite[];

  const create = async (options: { authenticated: boolean; url?: string; favorites?: Favorite[]; listFails?: boolean }): Promise<void> => {
    stored = options.favorites ?? [];
    api = new FakeApi()
      .on(listMyFavorites, () => {
        if (options.listFails) {
          throw problem(500, 'common.internal');
        }
        return stored;
      })
      .on(addFavorite, (p: { body: { targetId: string; targetKind: string } }) => {
        const created: Favorite = { id: 'f-1', targetId: p.body.targetId, targetKind: p.body.targetKind, available: true };
        stored = [created];
        return created;
      })
      .on(removeFavorite, () => {
        stored = [];
      });
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
        { provide: DIRECTORY_CONFIG, useValue: { directionsUrl: '', publicBaseUrl: 'https://patient.test' } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const auth = TestBed.inject(AuthService);
    auth.authenticated.set(options.authenticated);
    login = vi.fn<(path?: string) => void>();
    auth.login = login;
    await TestBed.inject(Router).navigateByUrl(options.url ?? '/directory/professionals/p-1');
    fixture = TestBed.createComponent(HostComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  beforeEach(() => {
    writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
  });

  it('Given_AnAnonymousVisitor_When_ChoosingTheFavorite_Then_TheyAreInvitedToSignInAndComeBackToTheRecord', async () => {
    await create({ authenticated: false });

    expect(screen.text('.record-actions__favorite')).toContain(T.directory.common.favoriteSignIn);
    await screen.click('.record-actions__favorite');

    expect(login).toHaveBeenCalledWith('/directory/professionals/p-1?favorite=add');
    expect(api.paramsOf(addFavorite)).toHaveLength(0);
  });

  it('Given_ASignedInPatient_When_ChoosingTheFavorite_Then_ItIsAddedOnceWithTheTargetAndTheButtonOffersToRemoveIt', async () => {
    await create({ authenticated: true });

    await screen.click('.record-actions__favorite');

    expect((api.paramsOf(addFavorite)[0] as { body: unknown }).body).toEqual({ targetKind: 'professional', targetId: 'p-1' });
    expect(screen.text('.record-actions__favorite')).toContain(T.directory.common.favoriteRemove);
    expect(notifications.summaries('success')).toEqual([T.directory.common.favoriteAdded]);
  });

  it('Given_AFavoriteTarget_When_Removing_Then_ItIsRemovedAndTheButtonOffersToAddItAgain', async () => {
    await create({ authenticated: true, favorites: [{ id: 'f-1', targetKind: 'professional', targetId: 'p-1', available: true }] });
    expect(screen.text('.record-actions__favorite')).toContain(T.directory.common.favoriteRemove);

    await screen.click('.record-actions__favorite');

    expect(api.paramsOf(removeFavorite)).toEqual([{ favoriteId: 'f-1' }]);
    expect(screen.text('.record-actions__favorite')).toContain(T.directory.common.favoriteAdd);
  });

  it.each([
    ['patient.favorite_limit_reached', ERR.patient.favorite_limit_reached],
    ['patient.favorite_already_exists', ERR.patient.favorite_already_exists],
    ['directory.not_found', ERR.directory.not_found],
  ])('Given_AServerRefusal_When_Adding_Then_TheTranslatedMessageIsVisible (%s)', async (code, message) => {
    await create({ authenticated: true });
    api.on(addFavorite, () => {
      throw problem(409, code);
    });

    await screen.click('.record-actions__favorite');

    expect(screen.text('.record-actions__error')).toContain(message);
    expect(notifications.summaries('error')[0]).toContain(message);
  });

  it('Given_TheReturnFromTheSignIn_When_TheRecordOpens_Then_TheFavoriteIsAddedAndTheParameterRemoved', async () => {
    await create({ authenticated: true, url: '/directory/professionals/p-1?favorite=add' });

    expect(api.paramsOf(addFavorite)).toHaveLength(1);
    expect(TestBed.inject(Router).url).toBe('/directory/professionals/p-1');
    expect(TestBed.inject(FavoritesService).find('professional', 'p-1')).toBeDefined();
  });

  it('Given_AnAlreadyFavoriteTarget_When_ReturningFromTheSignIn_Then_NoSecondAddIsMade', async () => {
    await create({
      authenticated: true,
      url: '/directory/professionals/p-1?favorite=add',
      favorites: [{ id: 'f-1', targetKind: 'professional', targetId: 'p-1', available: true }],
    });

    expect(api.paramsOf(addFavorite)).toHaveLength(0);
  });

  it('Given_ARemovalRefused_When_Removing_Then_TheFavoriteStaysAndTheErrorIsVisible', async () => {
    await create({ authenticated: true, favorites: [{ id: 'f-1', targetKind: 'professional', targetId: 'p-1', available: true }] });
    api.on(removeFavorite, () => {
      throw problem(404, 'patient.favorite_not_found');
    });

    await screen.click('.record-actions__favorite');

    expect(screen.text('.record-actions__error')).toContain(ERR.patient.favorite_not_found);
    expect(screen.text('.record-actions__favorite')).toContain(T.directory.common.favoriteRemove);
  });

  it('Given_AFailingFavoritesRead_When_ReturningFromTheSignIn_Then_TheErrorIsVisibleAndNothingIsAdded', async () => {
    await create({ authenticated: true, url: '/directory/professionals/p-1?favorite=add', listFails: true });

    expect(screen.el.querySelector('.record-actions__error')).not.toBeNull();
    expect(api.paramsOf(addFavorite)).toHaveLength(0);
  });

  it('Given_TheShareButton_When_Clicked_Then_ThePublicLinkOfTheRecordIsCopied', async () => {
    await create({ authenticated: false });

    await screen.click('.record-actions__share');

    expect(writeText).toHaveBeenCalledWith('https://patient.test/directory/professionals/p-1');
    expect(notifications.summaries('success')).toEqual([T.directory.common.linkCopied]);
  });

  it('Given_AClipboardFailure_When_Sharing_Then_AnErrorMessageIsShown', async () => {
    await create({ authenticated: false });
    writeText.mockRejectedValue(new Error('denied'));

    await screen.click('.record-actions__share');

    expect(notifications.summaries('error')).toEqual([T.directory.common.copyFailed]);
  });
});
