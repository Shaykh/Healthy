import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getMyEstablishments, getMyProfessionalProfile } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN } from '../../testing/translations';
import { HomeComponent } from './home.component';

const ID = '11111111-1111-4111-8111-111111111111';

/** Accueil du portail pro en tableau de bord (RCT-12-16) : tuiles « Mon profil » et « Mon établissement ». */
describe('HomeComponent (RCT-12-16)', () => {
  let ui: ScreenHarness;
  let fixture: ComponentFixture<HomeComponent>;

  const create = async (api: FakeApi, activeId: string | null = ID): Promise<void> => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: EN }), provideFakeApi(api)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    if (activeId) {
      TestBed.inject(ActiveEstablishmentService).set(activeId);
    }
    fixture = TestBed.createComponent(HomeComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  };

  const tile = (name: 'profile' | 'establishment'): HTMLElement => ui.el.querySelector(`.home__tile--${name}`) as HTMLElement;
  const badge = (name: 'profile' | 'establishment'): HTMLElement | null => tile(name).querySelector('.hy-status-badge');

  afterEach(() => sessionStorage.clear());

  it('Given_TheHomePage_When_Rendered_Then_TitleAndLeadAreShownAndTheComingSoonTextIsGone', async () => {
    await create(new FakeApi().on(getMyProfessionalProfile, () => ({})).on(getMyEstablishments, () => []));

    expect(ui.text('h1')).toContain('Seneya professional portal');
    expect(ui.text('.hy-page-header__intro')).toContain('The space for healthcare professionals');
    expect(ui.el.textContent).not.toContain('coming soon');
    expect(ui.el.querySelectorAll('.hd-stat-card').length).toBe(2);
  });

  it.each([
    ['verified', 'success', 'Verified'],
    ['pending', 'info', 'Pending verification'],
    ['draft', 'neutral', 'Draft'],
    ['rejected', 'danger', 'Rejected'],
    ['suspended', 'danger', 'Suspended'],
  ])('Given_AProfileWithStatus%s_When_Rendered_Then_BadgeSeverityIs%s', async (status, severity, label) => {
    await create(new FakeApi().on(getMyProfessionalProfile, () => ({ id: 'p1', verificationStatus: status })).on(getMyEstablishments, () => []));

    expect(badge('profile')?.getAttribute('data-severity')).toBe(severity);
    expect(badge('profile')?.textContent?.trim()).toBe(label);
    expect(tile('profile').querySelector('a')?.getAttribute('href')).toBe('/profile');
    expect(tile('profile').querySelector('a')?.textContent).toContain('Open my profile');
  });

  it('Given_NoProfile_When_Rendered_Then_InvitationToCreateItWithoutBadge', async () => {
    await create(
      new FakeApi()
        .on(getMyProfessionalProfile, () => {
          throw problem(404, 'staff.not_found');
        })
        .on(getMyEstablishments, () => []),
    );

    expect(badge('profile')).toBeNull();
    expect(tile('profile').textContent).toContain('not created your professional profile');
    expect(tile('profile').querySelector('a')?.getAttribute('href')).toBe('/profile');
    expect(tile('profile').querySelector('a')?.textContent).toContain('Create my profile');
  });

  it('Given_AProfileLoadError_When_Rendered_Then_TileWithoutStatusAndLinkKept', async () => {
    await create(
      new FakeApi()
        .on(getMyProfessionalProfile, () => {
          throw problem(500, 'internal.error');
        })
        .on(getMyEstablishments, () => []),
    );

    expect(badge('profile')).toBeNull();
    expect(tile('profile').textContent).not.toContain('not created your professional profile');
    expect(tile('profile').querySelector('a')?.getAttribute('href')).toBe('/profile');
  });

  it.each([
    ['published', 'success'],
    ['pending_verification', 'info'],
    ['rejected', 'danger'],
    ['draft', 'neutral'],
  ] as const)('Given_TheActiveEstablishmentIs%s_When_Rendered_Then_NameAndBadge%s', async (status, severity) => {
    await create(
      new FakeApi()
        .on(getMyProfessionalProfile, () => ({}))
        .on(getMyEstablishments, () => [
          { id: '22222222-2222-4222-8222-222222222222', kind: 'clinic', name: 'Autre', status: 'verified' },
          { id: ID, kind: 'clinic', name: 'Clinique du Plateau', status },
        ]),
    );

    expect(tile('establishment').textContent).toContain('Clinique du Plateau');
    expect(badge('establishment')?.getAttribute('data-severity')).toBe(severity);
    expect(tile('establishment').querySelector('a')?.getAttribute('href')).toBe('/establishment');
    expect(tile('establishment').querySelector('a')?.textContent).toContain('Open my establishment');
  });

  it('Given_NoActiveEstablishment_When_Rendered_Then_InvitationToCreateOne', async () => {
    await create(new FakeApi().on(getMyProfessionalProfile, () => ({})).on(getMyEstablishments, () => []), null);

    expect(badge('establishment')).toBeNull();
    expect(tile('establishment').textContent).toContain('No active establishment yet');
    expect(tile('establishment').querySelector('a')?.getAttribute('href')).toBe('/establishment');
    expect(tile('establishment').querySelector('a')?.textContent).toContain('Create my establishment');
  });

  it('Given_AnEstablishmentsLoadError_When_Rendered_Then_TileWithoutStatusAndLinkKept', async () => {
    await create(
      new FakeApi()
        .on(getMyProfessionalProfile, () => ({}))
        .on(getMyEstablishments, () => {
          throw problem(500, 'internal.error');
        }),
    );

    expect(badge('establishment')).toBeNull();
    expect(tile('establishment').querySelector('a')?.getAttribute('href')).toBe('/establishment');
  });

  it('Given_NoApiClient_When_Rendered_Then_BothTilesStillShowTheirLinks', async () => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: EN })] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(HomeComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();

    expect(badge('profile')).toBeNull();
    expect(tile('profile').querySelector('a')?.getAttribute('href')).toBe('/profile');
    expect(tile('establishment').querySelector('a')?.getAttribute('href')).toBe('/establishment');
  });
});
