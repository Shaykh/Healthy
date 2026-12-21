import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getProfessionalPublicProfile, listReferentials, ProfessionalPublicProfile } from '@healthy/shared/api';
import { AUTH_CONFIG } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { LeafletLoader } from '@healthy/shared/map';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, T } from '../../../testing/translations';
import { ProfessionalProfileComponent } from './professional-profile.component';

const PROFILE: ProfessionalPublicProfile = {
  id: 'p-1',
  displayName: 'Dr Awa Kouassi',
  verified: true,
  profession: 'doctor',
  gender: 'female',
  specialties: ['pediatrics'],
  bio: 'Pédiatre depuis dix ans.',
  feeMinXof: 15000,
  acceptedPaymentMeans: ['on_site', 'online'],
  acts: [
    { id: 'a-1', label: 'Consultation', feeXof: 15000, durationMinutes: 30, depositXof: 5000, cmuCovered: true, establishmentId: 'e-1' },
    { id: 'a-2', label: 'Vaccination', feeXof: 20000, cmuCovered: false },
  ],
  practiceSites: [
    { id: 's-1', name: 'Cabinet Yopougon', establishmentName: 'Clinique A', commune: 'yopougon', addressLine: 'Rue 1', location: { latitude: 5.3, longitude: -4.1 } },
    { id: 's-2', name: 'Cabinet Plateau', establishmentName: 'Clinique B', commune: 'plateau', landmark: 'Près de la poste' },
  ],
};

describe('ProfessionalProfileComponent (US-023, RG-025, RG-026, D1)', () => {
  let api: FakeApi;
  let screen: ScreenHarness;

  const open = async (handler: () => ProfessionalPublicProfile = () => PROFILE): Promise<void> => {
    api = new FakeApi()
      .on(getProfessionalPublicProfile, handler)
      .on(listReferentials, (p: { kind: string }) => (p.kind === 'specialties' ? [{ code: 'pediatrics', label: 'Pediatrics' }] : p.kind === 'communes' ? [{ code: 'yopougon', label: 'Yopougon' }, { code: 'plateau', label: 'Plateau' }] : []));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'directory/professionals/:id', component: ProfessionalProfileComponent }, { path: 'search', children: [] }]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(new FakeNotifications()),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
        { provide: LeafletLoader, useValue: { load: () => Promise.reject(new Error('none')) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/directory/professionals/p-1');
    screen = new ScreenHarness(harness.fixture);
    await screen.settle();
  };

  it('Given_APublishedProfessional_When_Opened_Then_TheRecordIsReadByTheRouteIdentifier', async () => {
    await open();

    expect(api.paramsOf(getProfessionalPublicProfile)).toEqual([{ professionalId: 'p-1' }]);
    expect(screen.text('h1')).toContain('Dr Awa Kouassi');
  });

  it('Given_AVerifiedProfessional_When_Opened_Then_TheVerifiedBadgeSpecialtiesAndBioAreShown', async () => {
    await open();

    expect(screen.el.querySelector('.professional__verified')).not.toBeNull();
    expect(screen.text('.professional__specialties')).toContain('Pediatrics');
    expect(screen.text('.professional__bio')).toContain('Pédiatre depuis dix ans.');
  });

  it('Given_AnUnverifiedProfessional_When_Opened_Then_NoVerifiedBadgeIsShown', async () => {
    await open(() => ({ ...PROFILE, verified: false }));

    expect(screen.el.querySelector('.professional__verified')).toBeNull();
  });

  it('Given_Acts_When_Opened_Then_EachActShowsDurationFeeDepositAndCmuCoverage', async () => {
    await open();

    const rows = screen.el.querySelectorAll('li.professional__act');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Consultation');
    expect(rows[0].textContent).toContain('30 min');
    expect(rows[0].textContent).toContain('15000 XOF');
    expect(rows[0].textContent).toContain('Deposit: 5000 XOF');
    expect(rows[0].textContent).toContain('Covered by the CMU');
    expect(rows[1].textContent).not.toContain('Deposit');
    expect(rows[1].textContent).not.toContain('Covered by the CMU');
    expect(screen.text('.professional__fee-from')).toContain('From 15000 XOF');
  });

  it('Given_TwoEstablishments_When_Opened_Then_BothSitesAreListed', async () => {
    await open();

    expect(screen.el.querySelectorAll('hy-site-card')).toHaveLength(2);
    expect(screen.text('.professional__sites')).toContain('Clinique A');
    expect(screen.text('.professional__sites')).toContain('Clinique B');
  });

  it('Given_PaymentMeans_When_Opened_Then_TheyAreTranslated', async () => {
    await open();

    expect(screen.text('.professional__payment')).toContain('On site');
    expect(screen.text('.professional__payment')).toContain('Online deposit');
  });

  it('Given_NoAgendaYet_When_Opened_Then_NoSlotIsShownAndAMentionExplainsIt', async () => {
    await open();

    expect(screen.el.querySelector('.professional__slot')).toBeNull();
    expect(screen.text('.professional__no-slots')).toContain(T.directory.professional.noSlots);
  });

  it('Given_ANoActRecord_When_Opened_Then_AnEmptyMentionIsShown', async () => {
    await open(() => ({ ...PROFILE, acts: [], feeMinXof: undefined }));

    expect(screen.text('.professional__acts-empty')).toContain(T.directory.professional.actsEmpty);
  });

  it('Given_AMinimalRecord_When_Opened_Then_OptionalSectionsAreOmitted', async () => {
    await open(() => ({ id: 'p-1', displayName: 'Dr Seul' }));

    expect(screen.text('h1')).toContain('Dr Seul');
    expect(screen.el.querySelector('.professional__specialties')).toBeNull();
    expect(screen.el.querySelector('.professional__bio')).toBeNull();
    expect(screen.el.querySelector('.professional__payment')).toBeNull();
    expect(screen.el.querySelector('.professional__fee-from')).toBeNull();
    expect(screen.text('.professional__sites')).toContain(T.directory.professional.sitesEmpty);
  });

  it('Given_AnActWithoutDuration_When_Opened_Then_NoDurationIsShown', async () => {
    await open(() => ({ id: 'p-1', displayName: 'Dr', acts: [{ id: 'a', label: 'Soin', feeXof: 1000 }] }));

    expect(screen.text('li.professional__act')).not.toContain('min');
  });

  it('Given_AnUnpublishedRecord_When_Opened_Then_TheTranslatedNotFoundMessageAndABackLinkAreShown', async () => {
    await open(() => {
      throw problem(404, 'directory.not_found');
    });

    expect(screen.text('.professional__not-found')).toContain(ERR.directory.not_found);
    expect(screen.el.querySelector('a.professional__back')?.getAttribute('href')).toBe('/search');
    expect(screen.el.querySelector('h1.professional__title')).toBeNull();
  });

  it('Given_AServerError_When_Opened_Then_ARetryableErrorIsShown', async () => {
    await open(() => {
      throw problem(500, 'common.internal');
    });

    expect(screen.el.querySelector('.professional__error')).not.toBeNull();
    expect(screen.el.querySelector('.professional__not-found')).toBeNull();
  });

  it('Given_TheRecord_When_Opened_Then_FavoriteAndShareActionsAreOffered', async () => {
    await open();

    expect(screen.el.querySelector('hy-record-actions .record-actions__favorite')).not.toBeNull();
    expect(screen.el.querySelector('hy-record-actions .record-actions__share')).not.toBeNull();
  });
});
