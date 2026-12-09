import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';

import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';

import { ActiveEstablishmentService } from './active-establishment.service';
import { establishmentAdminGuard } from './establishment-admin.guard';

describe('establishmentAdminGuard (D16)', () => {
  const establishments = signal<EstablishmentMembership[]>([]);
  let enabled = true;

  const run = (): unknown =>
    TestBed.runInInjectionContext(() =>
      establishmentAdminGuard(new ActivatedRouteSnapshot(), {} as RouterStateSnapshot),
    );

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

    expect(run()).toBe(true);
  });

  it('Given_AdminOfTheActiveEstablishment_When_Activated_Then_Allows', () => {
    establishments.set([{ id: 'a', roles: ['establishment_admin'] }]);
    TestBed.inject(ActiveEstablishmentService).set('a');

    expect(run()).toBe(true);
  });

  it('Given_NonAdminRole_When_Activated_Then_RedirectsToMyEstablishment', () => {
    establishments.set([{ id: 'a', roles: ['secretary'] }]);
    TestBed.inject(ActiveEstablishmentService).set('a');

    const result = run();

    expect(result).toBeInstanceOf(UrlTree);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/establishment');
  });

  it('Given_AdminOfAnotherEstablishment_When_Activated_Then_Redirects', () => {
    establishments.set([{ id: 'b', roles: ['establishment_admin'] }]);
    TestBed.inject(ActiveEstablishmentService).set('a');

    expect(run()).toBeInstanceOf(UrlTree);
  });
});
