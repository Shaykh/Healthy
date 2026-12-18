import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { EstablishmentPublicProfile, getEstablishmentPublicProfile, listReferentials } from '@healthy/shared/api';
import { AUTH_CONFIG } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { LeafletLoader } from '@healthy/shared/map';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, T } from '../../../testing/translations';
import { EstablishmentProfileComponent } from './establishment-profile.component';

const PROFILE: EstablishmentPublicProfile = {
  id: 'e-1',
  name: 'Clinique du Plateau',
  kind: 'clinic',
  verified: true,
  acceptsCmu: true,
  services: ['pediatrics'],
  acceptedPaymentMeans: ['on_site'],
  sites: [{ id: 's-1', name: 'Site principal', commune: 'plateau', addressLine: 'Av. 1', landmark: 'Près du pont', openingHours: { text: '24h/24' }, location: { latitude: 5.32, longitude: -4.02 } }],
  practitioners: [
    { id: 'p-1', displayName: 'Dr Awa Kouassi', specialties: ['pediatrics'], verified: true },
    { id: 'p-2', displayName: 'Dr Moussa Traoré', specialties: [], verified: false },
  ],
};

describe('EstablishmentProfileComponent (US-024, D9)', () => {
  let screen: ScreenHarness;

  const open = async (handler: () => EstablishmentPublicProfile = () => PROFILE): Promise<FakeApi> => {
    const api = new FakeApi()
      .on(getEstablishmentPublicProfile, handler)
      .on(listReferentials, (p: { kind: string }) => (p.kind === 'specialties' ? [{ code: 'pediatrics', label: 'Pediatrics' }] : [{ code: 'plateau', label: 'Plateau' }]));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'directory/establishments/:id', component: EstablishmentProfileComponent }, { path: 'search', children: [] }]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(new FakeNotifications()),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
        { provide: LeafletLoader, useValue: { load: () => Promise.reject(new Error('none')) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/directory/establishments/e-1');
    screen = new ScreenHarness(harness.fixture);
    await screen.settle();
    return api;
  };

  it('Given_AnEstablishment_When_Opened_Then_NameBadgesServicesAndPaymentMeansAreShown', async () => {
    const api = await open();

    expect(api.paramsOf(getEstablishmentPublicProfile)).toEqual([{ establishmentId: 'e-1' }]);
    expect(screen.text('h1')).toContain('Clinique du Plateau');
    expect(screen.el.querySelector('.establishment__verified')).not.toBeNull();
    expect(screen.text('.establishment__services')).toContain('Pediatrics');
    expect(screen.text('.establishment__payment')).toContain('On site');
  });

  it('Given_AnEstablishmentUnderAgreement_When_Opened_Then_TheCmuMentionIsShown', async () => {
    await open();
    expect(screen.text('.establishment__cmu')).toContain(T.directory.establishment.cmuAccepted);
  });

  it('Given_AnEstablishmentNotUnderAgreement_When_Opened_Then_NoCmuMentionIsShown', async () => {
    await open(() => ({ ...PROFILE, acceptsCmu: false }));
    expect(screen.el.querySelector('.establishment__cmu')).toBeNull();
  });

  it('Given_Sites_When_Opened_Then_EachSiteShowsItsHoursAndLandmark', async () => {
    await open();

    expect(screen.el.querySelectorAll('hy-site-card')).toHaveLength(1);
    expect(screen.text('hy-site-card')).toContain('24h/24');
    expect(screen.text('hy-site-card')).toContain('Près du pont');
  });

  it('Given_PublishedPractitioners_When_Opened_Then_EachLinksToItsRecord', async () => {
    await open();

    const links = Array.from(screen.el.querySelectorAll('a.establishment__practitioner')).map((a) => a.getAttribute('href'));
    expect(links).toEqual(['/directory/professionals/p-1', '/directory/professionals/p-2']);
  });

  it('Given_NoPractitioner_When_Opened_Then_AnEmptyMentionIsShown', async () => {
    await open(() => ({ ...PROFILE, practitioners: [] }));
    expect(screen.text('.establishment__practitioners-empty')).toContain(T.directory.establishment.practitionersEmpty);
  });

  it('Given_AMinimalRecord_When_Opened_Then_OptionalSectionsAreOmitted', async () => {
    await open(() => ({ id: 'e-1', name: 'Petit cabinet' }));

    expect(screen.el.querySelector('.establishment__verified')).toBeNull();
    expect(screen.el.querySelector('.establishment__services')).toBeNull();
    expect(screen.el.querySelector('.establishment__payment')).toBeNull();
    expect(screen.text('.establishment__sites')).toContain(T.directory.establishment.sitesEmpty);
    expect(screen.text('.establishment__practitioners-empty')).toContain(T.directory.establishment.practitionersEmpty);
  });

  it('Given_AServerError_When_Opened_Then_ARetryableErrorIsShown', async () => {
    await open(() => {
      throw problem(500, 'common.internal');
    });

    expect(screen.el.querySelector('.establishment__error')).not.toBeNull();
    expect(screen.el.querySelector('.establishment__not-found')).toBeNull();
  });

  it('Given_AnUnpublishedRecord_When_Opened_Then_TheTranslatedNotFoundMessageIsShown', async () => {
    await open(() => {
      throw problem(404, 'directory.not_found');
    });

    expect(screen.text('.establishment__not-found')).toContain(ERR.directory.not_found);
    expect(screen.el.querySelector('h1')).toBeNull();
  });

  it('Given_TheRecord_When_Opened_Then_FavoriteAndShareActionsAreOffered', async () => {
    await open();
    expect(screen.el.querySelector('hy-record-actions')).not.toBeNull();
  });
});
