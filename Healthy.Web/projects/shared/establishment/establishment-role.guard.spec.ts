import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';

import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';

import { ActiveEstablishmentService } from './active-establishment.service';
import { establishmentRoleGuard, hasEstablishmentRole } from './establishment-role.guard';

describe('establishmentRoleGuard (REV-12-002)', () => {
  const establishments = signal<EstablishmentMembership[]>([]);
  let enabled = true;

  const run = (roles: string[]): unknown =>
    TestBed.runInInjectionContext(() => establishmentRoleGuard(roles)(new ActivatedRouteSnapshot(), {} as RouterStateSnapshot));

  beforeEach(() => {
    sessionStorage.clear();
    enabled = true;
    establishments.set([]);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isKeycloakEnabled: () => enabled, establishments } },
      ],
    });
  });

  afterEach(() => sessionStorage.clear());

  it('Given_KeycloakDisabled_When_Activated_Then_Allows', () => {
    enabled = false;

    expect(run(['practitioner'])).toBe(true);
  });

  it('Given_PractitionerOfTheActiveEstablishment_When_AdminOrPractitionerAllowed_Then_Allows', () => {
    establishments.set([{ id: 'a', roles: ['practitioner'] }]);
    TestBed.inject(ActiveEstablishmentService).set('a');

    expect(run(['establishment_admin', 'practitioner'])).toBe(true);
  });

  it('Given_Secretary_When_AdminOrPractitionerAllowed_Then_RedirectsToMyEstablishment', () => {
    establishments.set([{ id: 'a', roles: ['secretary'] }]);
    TestBed.inject(ActiveEstablishmentService).set('a');

    const result = run(['establishment_admin', 'practitioner']);

    expect(result).toBeInstanceOf(UrlTree);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/establishment');
  });

  it('Given_PractitionerOfAnotherEstablishment_When_Activated_Then_Redirects', () => {
    establishments.set([{ id: 'b', roles: ['practitioner'] }]);
    TestBed.inject(ActiveEstablishmentService).set('a');

    expect(run(['practitioner'])).toBeInstanceOf(UrlTree);
  });

  it('Given_Memberships_When_CheckingRoleOfActiveEstablishment_Then_OnlyTheActiveOneCounts', () => {
    const memberships = [
      { id: 'a', roles: ['secretary'] },
      { id: 'b', roles: ['practitioner'] },
    ];

    expect(hasEstablishmentRole(memberships, 'a', ['practitioner'])).toBe(false);
    expect(hasEstablishmentRole(memberships, 'b', ['practitioner'])).toBe(true);
  });
});
