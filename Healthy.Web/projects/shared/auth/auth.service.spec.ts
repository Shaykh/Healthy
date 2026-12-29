import { TestBed } from '@angular/core/testing';

import { AUTH_CONFIG, AUTH_POLICY_ROLES, AuthConfig } from './auth.config';
import { AUTH_SESSION_END, AuthService } from './auth.service';

/** Politiques de test : l'association réelle (back-office) est vérifiée par `policy.guard.spec.ts`. */
const TEST_POLICIES = { OnlyAdmin: ['admin'], DoctorOrNurse: ['doctor', 'nurse'] };

/** Faux Keycloak injecté dans le champ privé `keycloak` (D2 : faux objet simple). `Keycloak.init` de keycloak-js est un champ
 * d'instance qui redirige le navigateur (`check-sso`) : `initKeycloak` n'est donc testé que Keycloak désactivé ; la lecture du
 * jeton (`syncProfileFromToken`) est exercée à travers ce faux, la connexion réelle l'est par CT-07-001. */
class FakeKeycloak {
  token: string | undefined = 'fake-token';
  tokenParsed: unknown;
  loginOptions: unknown;
  logoutOptions: unknown;
  onAuthLogout?: () => void;
  updateTokenCalls: number[] = [];
  failUpdate = false;
  /** Valeur résolue par `updateToken` : `true` si le jeton a été renouvelé, `false` s'il était encore valable. */
  refreshed = true;
  updateToken(minValidity: number): Promise<boolean> {
    this.updateTokenCalls.push(minValidity);
    return this.failUpdate ? Promise.reject(new Error('expired')) : Promise.resolve(this.refreshed);
  }
  login(options: unknown): void {
    this.loginOptions = options;
  }
  logout(options: unknown): void {
    this.logoutOptions = options;
  }
}

describe('AuthService', () => {
  let service: AuthService;
  const config: AuthConfig = { enabled: false, url: '', realm: 'healthy', clientId: 'healthy-api' };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        { provide: AUTH_CONFIG, useValue: config },
        { provide: AUTH_POLICY_ROLES, useValue: TEST_POLICIES },
      ],
    });
  });

  describe('with Keycloak disabled', () => {
    beforeEach(() => {
      Object.assign(config, { enabled: false, url: '' });
      service = TestBed.inject(AuthService);
    });
    it('Given_KeycloakDisabled_When_InitKeycloak_Then_NotAuthenticatedAndNoError', async () => {
      await service.initKeycloak();

      expect(service.authenticated()).toBe(false);
      expect(service.initError()).toBeNull();
    });

    it('Given_KeycloakDisabled_When_Queried_Then_AlwaysLoggedInAndPolicySatisfied', () => {
      expect(service.isKeycloakEnabled()).toBe(false);
      expect(service.isLoggedIn()).toBe(true);
      expect(service.satisfiesPolicy('OnlyAdmin')).toBe(true);
    });

    it('Given_DevToken_When_GetAccessToken_Then_ReturnsOverride', () => {
      expect(service.getAccessToken()).toBeNull();

      service.setDevAccessToken('dev-token');

      expect(service.getAccessToken()).toBe('dev-token');
    });

    it('Given_DevToken_When_GetValidAccessToken_Then_ReturnsOverride', async () => {
      service.setDevAccessToken('dev-token');

      expect(await service.getValidAccessToken()).toBe('dev-token');
    });
  });

  describe('with Keycloak enabled', () => {
    const injectFakeKeycloak = (fake: FakeKeycloak): void => {
      (service as unknown as { keycloak: FakeKeycloak }).keycloak = fake;
    };

    const syncProfile = (fake: FakeKeycloak): void => {
      injectFakeKeycloak(fake);
      (service as unknown as { syncProfileFromToken: () => void }).syncProfileFromToken();
    };

    beforeEach(() => {
      Object.assign(config, { enabled: true, url: 'http://keycloak.test', clientId: 'healthy-api' });
      service = TestBed.inject(AuthService);
    });

    it('Given_UrlBlank_When_IsKeycloakEnabled_Then_False', () => {
      config.url = '  ';

      expect(service.isKeycloakEnabled()).toBe(false);
    });

    it('Given_RealmAndClientRoles_When_SyncProfile_Then_MergesRolesAndUsername', () => {
      const fake = new FakeKeycloak();
      fake.tokenParsed = {
        preferred_username: 'e2e-admin',
        realm_access: { roles: ['admin', 'user'] },
        resource_access: {
          'healthy-api': { roles: ['doctor', 'admin'] },
          'other-client': { roles: ['ignored'] },
        },
      };

      syncProfile(fake);

      expect(service.preferredUsername()).toBe('e2e-admin');
      expect([...service.effectiveRoles()].sort()).toEqual(['admin', 'doctor', 'user']);
    });

    it('Given_TokenWithoutRoles_When_SyncProfile_Then_NoRolesAndNoUsername', () => {
      const fake = new FakeKeycloak();
      fake.tokenParsed = {};

      syncProfile(fake);

      expect(service.preferredUsername()).toBeNull();
      expect(service.effectiveRoles()).toEqual([]);
    });

    it('Given_NoSession_When_IsLoggedIn_Then_False', () => {
      expect(service.isLoggedIn()).toBe(false);
    });

    it('Given_AuthenticatedFlag_When_IsLoggedIn_Then_True', () => {
      service.authenticated.set(true);

      expect(service.isLoggedIn()).toBe(true);
    });

    it('Given_Session_When_GetAccessToken_Then_ReturnsKeycloakToken', () => {
      injectFakeKeycloak(new FakeKeycloak());

      expect(service.getAccessToken()).toBe('fake-token');
    });

    it('Given_NoKeycloakInstance_When_GetAccessToken_Then_Null', () => {
      expect(service.getAccessToken()).toBeNull();
    });

    it('Given_KeycloakEnabled_When_SetDevAccessToken_Then_Ignored', () => {
      service.setDevAccessToken('dev-token');

      expect(service.getAccessToken()).toBeNull();
    });

    it('Given_Keycloak_When_Login_Then_RedirectsToAppRoot', () => {
      const fake = new FakeKeycloak();
      injectFakeKeycloak(fake);

      service.login();

      expect(fake.loginOptions).toEqual({ redirectUri: window.location.origin + '/' });
    });

    it('Given_APath_When_Login_Then_ReturnsToThatPath', () => {
      const fake = new FakeKeycloak();
      injectFakeKeycloak(fake);

      service.login('/invitation/abc');

      expect(fake.loginOptions).toEqual({ redirectUri: window.location.origin + '/invitation/abc' });
    });

    it('Given_ProfessionalIdClaim_When_SyncProfile_Then_ExposedElseNull', () => {
      const fake = new FakeKeycloak();
      fake.tokenParsed = { professional_id: 'p-1' };
      syncProfile(fake);
      expect(service.professionalId()).toBe('p-1');

      fake.tokenParsed = { professional_id: '' };
      syncProfile(fake);
      expect(service.professionalId()).toBeNull();
    });

    it('Given_PatientIdClaim_When_SyncProfile_Then_ExposedElseNull', () => {
      const fake = new FakeKeycloak();
      fake.tokenParsed = { patient_id: 'pt-1' };
      syncProfile(fake);
      expect(service.patientId()).toBe('pt-1');

      fake.tokenParsed = { patient_id: '' };
      syncProfile(fake);
      expect(service.patientId()).toBeNull();
    });

    it('Given_NameClaims_When_SyncProfile_Then_FirstAndLastNamesAreExposedTrimmedElseNull', () => {
      // Recette it. 12 (RCT-12-18) : prénom et nom saisis à l'inscription Keycloak, repris par « Mon profil ».
      const fake = new FakeKeycloak();
      fake.tokenParsed = { given_name: ' Alice ', family_name: 'Cooper' };
      syncProfile(fake);
      expect(service.givenName()).toBe('Alice');
      expect(service.familyName()).toBe('Cooper');

      fake.tokenParsed = { given_name: '   ', family_name: 42 };
      syncProfile(fake);
      expect(service.givenName()).toBeNull();
      expect(service.familyName()).toBeNull();
    });

    it('Given_NoKeycloak_When_RefreshToken_Then_False', async () => {
      expect(await service.refreshToken()).toBe(false);
    });

    it('Given_Keycloak_When_RefreshToken_Then_ForcesUpdateAndRereadsClaims', async () => {
      const fake = new FakeKeycloak();
      fake.tokenParsed = { professional_id: 'p-2' };
      injectFakeKeycloak(fake);

      expect(await service.refreshToken()).toBe(true);

      expect(fake.updateTokenCalls).toEqual([-1]);
      expect(service.professionalId()).toBe('p-2');
    });

    it('Given_UpdateTokenFails_When_RefreshToken_Then_False', async () => {
      const fake = new FakeKeycloak();
      fake.failUpdate = true;
      injectFakeKeycloak(fake);

      expect(await service.refreshToken()).toBe(false);
    });

    it('Given_NoKeycloak_When_GetValidAccessToken_Then_Null', async () => {
      expect(await service.getValidAccessToken()).toBeNull();
    });

    it('Given_TokenAboutToExpire_When_GetValidAccessToken_Then_RenewsWith30sMarginAndRereadsClaims', async () => {
      const fake = new FakeKeycloak();
      fake.token = 'renewed-token';
      fake.tokenParsed = { professional_id: 'p-3' };
      injectFakeKeycloak(fake);

      expect(await service.getValidAccessToken()).toBe('renewed-token');

      expect(fake.updateTokenCalls).toEqual([30]);
      expect(service.professionalId()).toBe('p-3');
    });

    it('Given_TokenStillValid_When_GetValidAccessToken_Then_ReturnsItWithoutRereadingClaims', async () => {
      const fake = new FakeKeycloak();
      fake.refreshed = false;
      fake.tokenParsed = { professional_id: 'p-4' };
      injectFakeKeycloak(fake);

      expect(await service.getValidAccessToken()).toBe('fake-token');

      expect(service.professionalId()).toBeNull();
    });

    it('Given_RenewalFails_When_GetValidAccessToken_Then_ReturnsCurrentTokenForTheServerToRefuse', async () => {
      const fake = new FakeKeycloak();
      fake.failUpdate = true;
      injectFakeKeycloak(fake);

      expect(await service.getValidAccessToken()).toBe('fake-token');
    });

    it('Given_KeycloakWithoutToken_When_GetValidAccessToken_Then_Null', async () => {
      const fake = new FakeKeycloak();
      fake.failUpdate = true;
      fake.token = undefined;
      injectFakeKeycloak(fake);

      expect(await service.getValidAccessToken()).toBeNull();
    });

    it('Given_Keycloak_When_Logout_Then_RedirectsToAppRoot', () => {
      const fake = new FakeKeycloak();
      injectFakeKeycloak(fake);

      service.logout();

      expect(fake.logoutOptions).toEqual({ redirectUri: window.location.origin + '/' });
    });

    it('Given_MixedCaseRole_When_HasRole_Then_MatchesCaseInsensitively', () => {
      service.effectiveRoles.set(['Admin']);

      expect(service.hasRole('ADMIN')).toBe(true);
      expect(service.hasRole('doctor')).toBe(false);
    });

    it('Given_OneOfRequiredRoles_When_SatisfiesPolicy_Then_TrueOtherwiseFalse', () => {
      service.effectiveRoles.set(['nurse']);

      expect(service.satisfiesPolicy('DoctorOrNurse')).toBe(true);
      expect(service.satisfiesPolicy('OnlyAdmin')).toBe(false);
    });
  });
});

describe('AuthService : fin de session', () => {
  it('Given_CleanupsRegistered_When_LoggingOut_Then_TheyRunBeforeTheRedirection', () => {
    const calls: string[] = [];
    TestBed.configureTestingModule({
      providers: [
        { provide: AUTH_CONFIG, useValue: { enabled: true, url: 'http://kc.test', realm: 'patients', clientId: 'x' } },
        { provide: AUTH_SESSION_END, useValue: () => calls.push('cleanup'), multi: true },
      ],
    });
    const service = TestBed.inject(AuthService);
    (service as unknown as { keycloak: { logout: () => void } }).keycloak = { logout: () => calls.push('logout') };

    service.logout();

    expect(calls).toEqual(['cleanup', 'logout']);
  });
});
