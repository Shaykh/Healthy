import { TestBed } from '@angular/core/testing';

import { overrideEnvironment } from '../../testing/environment-override';
import { AuthService } from './auth.service';
import { Policies } from './policies';
import { Roles } from './roles';

/** Faux Keycloak injecté dans le champ privé `keycloak` (D2 : faux objet simple). `Keycloak.init` de keycloak-js est un champ
 * d'instance qui redirige le navigateur (`check-sso`) : `initKeycloak` n'est donc testé que Keycloak désactivé ; la lecture du
 * jeton (`syncProfileFromToken`) est exercée à travers ce faux, la connexion réelle l'est par CT-07-001. */
class FakeKeycloak {
  token: string | undefined = 'fake-token';
  tokenParsed: unknown;
  loginOptions: unknown;
  logoutOptions: unknown;
  login(options: unknown): void {
    this.loginOptions = options;
  }
  logout(options: unknown): void {
    this.logoutOptions = options;
  }
}

describe('AuthService', () => {
  let service: AuthService;
  let restoreEnvironment: () => void;

  describe('with Keycloak disabled', () => {
    beforeEach(() => {
      restoreEnvironment = overrideEnvironment({ keycloak: { enabled: false, url: '' } });
      service = TestBed.inject(AuthService);
    });
    afterEach(() => restoreEnvironment());

    it('Given_KeycloakDisabled_When_InitKeycloak_Then_NotAuthenticatedAndNoError', async () => {
      await service.initKeycloak();

      expect(service.authenticated()).toBe(false);
      expect(service.initError()).toBeNull();
    });

    it('Given_KeycloakDisabled_When_Queried_Then_AlwaysLoggedInAndPolicySatisfied', () => {
      expect(service.isKeycloakEnabled()).toBe(false);
      expect(service.isLoggedIn()).toBe(true);
      expect(service.satisfiesPolicy(Policies.RequireAdmin)).toBe(true);
    });

    it('Given_DevToken_When_GetAccessToken_Then_ReturnsOverride', () => {
      expect(service.getAccessToken()).toBeNull();

      service.setDevAccessToken('dev-token');

      expect(service.getAccessToken()).toBe('dev-token');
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
      restoreEnvironment = overrideEnvironment({
        keycloak: { enabled: true, url: 'http://keycloak.test', clientId: 'healthy-api' },
      });
      service = TestBed.inject(AuthService);
    });

    afterEach(() => restoreEnvironment());

    it('Given_UrlBlank_When_IsKeycloakEnabled_Then_False', () => {
      restoreEnvironment();
      restoreEnvironment = overrideEnvironment({ keycloak: { enabled: true, url: '  ' } });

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
      service.effectiveRoles.set([Roles.Nurse]);

      expect(service.satisfiesPolicy(Policies.RequireDoctorOrNurse)).toBe(true);
      expect(service.satisfiesPolicy(Policies.RequireAdmin)).toBe(false);
    });
  });
});
