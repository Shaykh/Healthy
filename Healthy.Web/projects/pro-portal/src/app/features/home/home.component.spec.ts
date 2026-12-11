import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getMyEstablishments, getMyProfessionalProfile } from '@healthy/shared/api';
import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';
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

  /** Compte simulé : Keycloak actif et appartenances du jeton (RCT-12-17). */
  const authProvider = (memberships: EstablishmentMembership[] = [], keycloak = true) => ({
    provide: AuthService,
    useValue: { isKeycloakEnabled: () => keycloak, establishments: () => memberships },
  });

  const create = async (
    api: FakeApi,
    activeId: string | null = ID,
    memberships: EstablishmentMembership[] = [],
    keycloak = true,
  ): Promise<void> => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideTestTransloco({ en: EN }), provideFakeApi(api), authProvider(memberships, keycloak)],
    });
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
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: EN }), authProvider()] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(HomeComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();

    expect(badge('profile')).toBeNull();
    expect(tile('profile').querySelector('a')?.getAttribute('href')).toBe('/profile');
    expect(tile('establishment').querySelector('a')?.getAttribute('href')).toBe('/establishment');
  });

  describe('Comptes non soignants (RCT-12-17)', () => {
    const noProfile = (): FakeApi =>
      new FakeApi()
          .on(getMyProfessionalProfile, () => {
            throw problem(404, 'staff.not_found');
          })
          .on(getMyEstablishments, () => []);
    const SECRETARY = [{ id: ID, roles: ['secretary'] }];

    it('Given_NonClinicalOnlyWithoutProfile_When_Rendered_Then_ShortMessageReplacesTheInvitation', async () => {
      await create(noProfile(), ID, SECRETARY);

      expect(tile('profile').textContent).toContain('No verification needed for your role');
      expect(tile('profile').textContent).not.toContain('not created your professional profile');
      expect(tile('profile').querySelector('a')?.textContent).not.toContain('Create my profile');
      expect(tile('profile').querySelector('a')?.getAttribute('href')).toBe('/profile');
    });

    it.each([
      ['a practitioner', [{ id: ID, roles: ['practitioner'] }], true],
      ['no membership', [], true],
      ['Keycloak disabled', SECRETARY, false],
    ])('Given_%s_When_NoProfile_Then_TheInvitationIsUnchanged', async (_name, memberships, keycloak) => {
      await create(noProfile(), ID, memberships, keycloak);

      expect(tile('profile').textContent).toContain('not created your professional profile');
      expect(tile('profile').textContent).not.toContain('No verification needed');
      expect(tile('profile').querySelector('a')?.textContent).toContain('Create my profile');
    });

    it('Given_NonClinicalOnlyWithAMinimalProfileWithoutProfession_When_Rendered_Then_ShortMessageWithoutBadge', async () => {
      // RCT-12-19 : profil minimal de l'invitation (sans profession) : rien à vérifier, pas de badge « Brouillon ».
      await create(
        new FakeApi().on(getMyProfessionalProfile, () => ({ id: 'p1', verificationStatus: 'draft' })).on(getMyEstablishments, () => []),
        ID,
        SECRETARY,
      );

      expect(badge('profile')).toBeNull();
      expect(tile('profile').textContent).toContain('No verification needed for your role');
      expect(tile('profile').querySelector('a')?.textContent).not.toContain('Create my profile');
    });

    it('Given_NonClinicalOnlyWithAProfile_When_Rendered_Then_StatusTileIsUnchanged', async () => {
      // RCT-12-19 : profil réel (profession renseignée). Ce test utilisait un profil sans profession, cas désormais couvert
      // par le test précédent ; la profession est ajoutée pour garder le scénario « profil réel », assertions inchangées.
      await create(
        new FakeApi()
          .on(getMyProfessionalProfile, () => ({ id: 'p1', profession: 'doctor', verificationStatus: 'draft' }))
          .on(getMyEstablishments, () => []),
        ID,
        SECRETARY,
      );

      expect(badge('profile')?.textContent?.trim()).toBe('Draft');
      expect(tile('profile').textContent).not.toContain('No verification needed');
    });
  });
});
