import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';

import { ActiveEstablishmentService } from './active-establishment.service';
import { initEstablishmentContext } from './establishment-context';

describe('initEstablishmentContext (D11)', () => {
  const setup = (enabled: boolean, memberships: EstablishmentMembership[]): ActiveEstablishmentService => {
    sessionStorage.clear();
    const auth = { isKeycloakEnabled: () => enabled, establishments: signal(memberships) };
    TestBed.configureTestingModule({ providers: [{ provide: AuthService, useValue: auth }] });
    return TestBed.inject(ActiveEstablishmentService);
  };

  afterEach(() => sessionStorage.clear());

  it('Given_KeycloakDisabled_When_Initialised_Then_ThePresetEstablishmentIsKept', () => {
    const active = setup(false, []);
    active.set('est-dev');

    TestBed.runInInjectionContext(() => initEstablishmentContext());

    expect(active.establishmentId()).toBe('est-dev');
  });

  it('Given_AccountWithOneEstablishment_When_Initialised_Then_ItBecomesActive', () => {
    const active = setup(true, [{ id: 'est-1', roles: ['secretary'] }]);

    TestBed.runInInjectionContext(() => initEstablishmentContext());

    expect(active.establishmentId()).toBe('est-1');
  });

  it('Given_AccountWithoutEstablishment_When_Initialised_Then_NoneIsActive', () => {
    const active = setup(true, []);
    active.set('est-old');

    TestBed.runInInjectionContext(() => initEstablishmentContext());

    expect(active.establishmentId()).toBeNull();
  });
});
