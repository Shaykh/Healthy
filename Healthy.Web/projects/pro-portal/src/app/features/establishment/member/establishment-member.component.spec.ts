import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { EstablishmentSummary } from '@healthy/shared/api';
import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';
import { ActiveEstablishmentService, EstablishmentNamesService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import enShared from '../../../../../../shared/i18n/assets/en.json';
import enPortal from '../../../../../public/i18n/en.json';
import { EN } from '../../../testing/translations';
import { EstablishmentMemberComponent } from './establishment-member.component';
import { EstablishmentPageComponent } from './establishment-page.component';

const ID = '11111111-1111-4111-8111-111111111111';
const OTHER = '22222222-2222-4222-8222-222222222222';

/**
 * Recette it. 12 (RCT-12-15) : un membre invité (praticien, secrétaire…) ouvrait « Mon établissement », dont la page lit
 * l'établissement et ses sites par des routes réservées à l'administrateur (POL-111) : « Accès refusé ». Il voit désormais
 * une vue de membre, sans appel réservé à l'administrateur.
 */
describe('EstablishmentPageComponent (RCT-12-15)', () => {
  const memberships = signal<EstablishmentMembership[]>([]);
  const summaries = signal<EstablishmentSummary[]>([]);
  const load = vi.fn(() => Promise.resolve());
  let keycloak = true;
  let fixture: ComponentFixture<EstablishmentPageComponent>;

  const create = async (roles: string[] | null, activeId: string | null = ID): Promise<HTMLElement> => {
    sessionStorage.clear();
    memberships.set(roles === null ? [] : [{ id: ID, roles }]);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        { provide: AuthService, useValue: { isKeycloakEnabled: () => keycloak, establishments: memberships, professionalId: signal(null) } },
        {
          provide: EstablishmentNamesService,
          useValue: { load, summaries, nameOf: (id: string) => summaries().find((s) => s.id === id)?.name ?? id },
        },
      ],
    });
    // La vue d'administration existante est remplacée par un marqueur : son comportement est couvert par ses propres tests.
    TestBed.overrideComponent(EstablishmentPageComponent, {
      set: { template: `@if (memberOnly()) { <hy-establishment-member /> } @else { <p class="admin-view"></p> }` },
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    if (activeId) {
      TestBed.inject(ActiveEstablishmentService).set(activeId);
    }
    fixture = TestBed.createComponent(EstablishmentPageComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    keycloak = true;
    load.mockClear();
    summaries.set([{ id: ID, kind: 'clinic', name: 'Clinique du Plateau', status: 'published' }]);
  });

  afterEach(() => sessionStorage.clear());

  it.each([['practitioner'], ['secretary'], ['reception'], ['replacement'], ['establishment_billing']])(
    'Given_A%sWhoIsNotAdmin_When_MyEstablishmentIsOpened_Then_TheMemberViewIsShown',
    async (role) => {
      const el = await create([role]);

      expect(el.querySelector('hy-establishment-member')).not.toBeNull();
      expect(el.querySelector('.admin-view')).toBeNull();
    },
  );

  it.each([
    ['an establishment admin', ['establishment_admin', 'practitioner'], ID],
    ['a user without establishment', null, null],
    ['a user whose active establishment is not in the token', ['practitioner'], OTHER],
  ])('Given_%s_When_MyEstablishmentIsOpened_Then_TheExistingViewIsShown', async (_label, roles, activeId) => {
    const el = await create(roles as string[] | null, activeId as string | null);

    expect(el.querySelector('hy-establishment-member')).toBeNull();
    expect(el.querySelector('.admin-view')).not.toBeNull();
  });

  it('Given_NoKeycloak_When_MyEstablishmentIsOpened_Then_TheExistingViewIsShown', async () => {
    keycloak = false;
    const el = await create(['practitioner']);

    expect(el.querySelector('.admin-view')).not.toBeNull();
  });

  it('Given_TheMemberViewShown_When_TheUserBecomesAdmin_Then_TheViewSwitchesWithoutNavigation', async () => {
    const el = await create(['secretary']);

    memberships.set([{ id: ID, roles: ['establishment_admin'] }]);
    await fixture.whenStable();

    expect(el.querySelector('.admin-view')).not.toBeNull();
  });
});

describe('EstablishmentMemberComponent (RCT-12-15)', () => {
  const memberships = signal<EstablishmentMembership[]>([]);
  const summaries = signal<EstablishmentSummary[]>([]);
  const load = vi.fn(() => Promise.resolve());

  const create = async (roles: string[]): Promise<HTMLElement> => {
    sessionStorage.clear();
    memberships.set([{ id: ID, roles }]);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        { provide: AuthService, useValue: { isKeycloakEnabled: () => true, establishments: memberships, professionalId: signal(null) } },
        {
          provide: EstablishmentNamesService,
          useValue: { load, summaries, nameOf: (id: string) => summaries().find((s) => s.id === id)?.name ?? id },
        },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(ID);
    const fixture = TestBed.createComponent(EstablishmentMemberComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    load.mockClear();
    summaries.set([{ id: ID, kind: 'clinic', name: 'Clinique du Plateau', status: 'published' }]);
  });

  afterEach(() => sessionStorage.clear());

  it('Given_APractitioner_When_Shown_Then_NameStatusRolesAndTheActsLinkAreDisplayed', async () => {
    const el = await create(['practitioner', 'secretary']);

    expect(load).toHaveBeenCalled();
    expect(el.querySelector('h1')?.textContent).toContain(enPortal.establishment.title);
    expect(el.querySelector('.establishment-member__name')?.textContent).toContain('Clinique du Plateau');
    expect(el.querySelector('.establishment-member__status')?.textContent).toContain(enPortal.establishment.status.published);
    expect(el.querySelector('.establishment-member__roles')?.textContent?.replace(/\s+/g, ' ')).toContain(
      `${enShared.membership.roles.practitioner}, ${enShared.membership.roles.secretary}`,
    );
    expect(el.querySelector('.establishment-member__hint')?.textContent).toContain(enPortal.establishmentMember.managedByAdmins);
    const links = el.querySelectorAll('a');
    expect(links).toHaveLength(1);
    expect(links[0].getAttribute('href')).toBe('/establishment/acts');
    expect(links[0].textContent).toContain(enPortal.establishment.links.acts);
  });

  it('Given_ASecretary_When_Shown_Then_NoActsLinkIsOffered', async () => {
    const el = await create(['secretary']);

    expect(el.querySelectorAll('a')).toHaveLength(0);
  });

  it('Given_NoMembershipForTheActiveEstablishmentInTheToken_When_Shown_Then_NoRoleNorActsLinkIsDisplayed', async () => {
    const el = await create(['practitioner']);

    memberships.set([{ id: OTHER, roles: ['practitioner'] }]);
    TestBed.tick();

    expect(el.querySelector('.establishment-member__roles')?.textContent?.trim()).toBe(enPortal.establishmentMember.rolesLabel);
    expect(el.querySelectorAll('a')).toHaveLength(0);
  });

  it('Given_TheNameNotYetKnown_When_Shown_Then_TheIdentifierIsShownWithoutStatus', async () => {
    summaries.set([]);
    const el = await create(['reception']);

    expect(el.querySelector('.establishment-member__name')?.textContent).toContain(ID);
    expect(el.querySelector('.establishment-member__status')).toBeNull();
  });

  // Présentation des écrans (RCT-12-16) : badge de statut, sévérité attendue par statut.
  it.each([
    ['published', 'success'],
    ['pending_verification', 'info'],
    ['suspended', 'danger'],
  ] as const)('Given_AnEstablishmentWithStatus%s_When_Shown_Then_TheStatusBadgeSeverityIs%s', async (status, severity) => {
    summaries.set([{ id: ID, kind: 'clinic', name: 'Clinique du Plateau', status }]);
    const el = await create(['secretary']);

    expect(el.querySelector('.establishment-member__status .hy-status-badge')?.getAttribute('data-severity')).toBe(severity);
  });
});
