import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';

import { AgendaScope } from './agenda-scope';

const E1 = '11111111-1111-4111-8111-111111111111';
const E2 = '22222222-2222-4222-8222-222222222222';

describe('AgendaScope (POL-153, POL-154, D7)', () => {
  const scopeFor = (roles: string[] | null, keycloak = true): AgendaScope => {
    TestBed.configureTestingModule({
      providers: [
        {
          provide: AuthService,
          useValue: {
            isKeycloakEnabled: () => keycloak,
            establishments: signal(roles ? [{ id: E1, roles }, { id: E2, roles: ['reception'] }] : []),
            professionalId: signal('prof-1'),
          },
        },
      ],
    });
    TestBed.inject(ActiveEstablishmentService).set(E1);
    return TestBed.inject(AgendaScope);
  };

  afterEach(() => sessionStorage.clear());

  it('Given_APractitioner_When_Scoped_Then_HeManagesHisOwnAgendaOnly', () => {
    const scope = scopeFor(['practitioner']);

    expect(scope.canManage()).toBe(true);
    expect(scope.ownOnly()).toBe(true);
    expect(scope.ownProfessionalId()).toBe('prof-1');
  });

  it('Given_AReplacement_When_Scoped_Then_HeReadsHisOwnAgendaWithoutManagingIt', () => {
    const scope = scopeFor(['replacement']);

    expect(scope.canRead()).toBe(true);
    expect(scope.canManage()).toBe(false);
    expect(scope.ownOnly()).toBe(true);
  });

  it('Given_ASecretary_When_Scoped_Then_SheManagesEveryPractitionerOfTheEstablishment', () => {
    const scope = scopeFor(['secretary']);

    expect(scope.canManage()).toBe(true);
    expect(scope.ownOnly()).toBe(false);
  });

  it('Given_Reception_When_Scoped_Then_SheReadsEveryAgendaWithoutManaging', () => {
    const scope = scopeFor(['reception']);

    expect(scope.canRead()).toBe(true);
    expect(scope.canManage()).toBe(false);
    expect(scope.ownOnly()).toBe(false);
  });

  it('Given_APractitionerWhoIsAlsoSecretary_When_Scoped_Then_HeIsNotLimitedToHisOwnAgenda', () => {
    const scope = scopeFor(['practitioner', 'secretary']);

    expect(scope.ownOnly()).toBe(false);
  });

  it('Given_AnEstablishmentWithoutAgendaRole_When_Scoped_Then_NothingIsAllowed', () => {
    TestBed.configureTestingModule({
      providers: [{ provide: AuthService, useValue: { isKeycloakEnabled: () => true, establishments: signal([{ id: E1, roles: ['billing'] }]), professionalId: signal(null) } }],
    });
    TestBed.inject(ActiveEstablishmentService).set(E1);
    const scope = TestBed.inject(AgendaScope);

    expect(scope.canRead()).toBe(false);
    expect(scope.canManage()).toBe(false);
  });

  it('Given_NoKeycloak_When_Scoped_Then_DevelopmentModeBehavesAsAnAdministrator', () => {
    const scope = scopeFor(null, false);

    expect(scope.canManage()).toBe(true);
    expect(scope.ownOnly()).toBe(false);
  });

  it('Given_TheActiveEstablishmentChanges_When_Scoped_Then_RolesFollowTheActiveEstablishment', () => {
    const scope = scopeFor(['secretary']);
    TestBed.inject(ActiveEstablishmentService).set(E2);

    expect(scope.canManage()).toBe(false);
    expect(scope.canRead()).toBe(true);
  });
  it.each([
    [['practitioner'], true],
    [['replacement'], true],
    [['secretary'], true],
    [['reception'], true],
    [['establishment_admin'], false],
  ])('Given_Roles_When_Scoped_Then_CancellingFollowsPol152 (%s)', (roles, allowed) => {
    expect(scopeFor(roles).canCancel()).toBe(allowed);
  });

  it('Given_NoKeycloak_When_Scoped_Then_CancellingIsOffered', () => {
    expect(scopeFor(null, false).canCancel()).toBe(true);
  });

});
