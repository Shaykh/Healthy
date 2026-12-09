import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';

import { overrideEnvironment } from '../../testing/environment-override';
import { provideBackofficeAuth } from './auth-providers';
import { AuthService } from '@healthy/shared/auth';
import { Policies, PolicyName } from './policies';
import { policyGuard } from './policy.guard';
import { Roles } from './roles';

/** Cas par policy : rôles autorisés et rôles refusés. Reflète `POLICY_REQUIRED_ROLES` et docs/SECURITE.md. */
const POLICY_CASES: { policy: PolicyName; allowed: string[]; denied: string[] }[] = [
  {
    policy: Policies.RequireAdmin,
    allowed: [Roles.Admin],
    denied: [Roles.User, Roles.Doctor, Roles.BillingStaff],
  },
  {
    policy: Policies.RequireDoctorOrNurse,
    allowed: [Roles.Doctor, Roles.Nurse],
    denied: [Roles.Admin, Roles.Receptionist, Roles.BillingStaff, Roles.User],
  },
  {
    policy: Policies.RequireBillingStaff,
    allowed: [Roles.Admin, Roles.BillingStaff],
    denied: [Roles.Doctor, Roles.Nurse, Roles.Receptionist, Roles.User],
  },
  {
    policy: Policies.RequireReceptionistOrAbove,
    allowed: [Roles.Admin, Roles.Doctor, Roles.Nurse, Roles.Receptionist],
    denied: [Roles.BillingStaff, Roles.User],
  },
  {
    policy: Policies.RequireMedicalRecords,
    allowed: [Roles.Admin, Roles.Doctor, Roles.Nurse],
    denied: [Roles.Receptionist, Roles.BillingStaff, Roles.User],
  },
  {
    policy: Policies.RequireVerifier,
    allowed: [Roles.Verifier, Roles.PlatformAdmin],
    denied: [Roles.Support, Roles.Admin, Roles.User],
  },
  {
    policy: Policies.RequirePlatformAdmin,
    allowed: [Roles.PlatformAdmin],
    denied: [Roles.Verifier, Roles.Support, Roles.Admin],
  },
  {
    policy: Policies.RequireSupport,
    allowed: [Roles.Support, Roles.PlatformAdmin],
    denied: [Roles.Verifier, Roles.Admin, Roles.User],
  },
  {
    policy: Policies.RequireStaffMember,
    allowed: [Roles.Admin, Roles.Doctor, Roles.Nurse, Roles.Receptionist, Roles.BillingStaff],
    denied: [Roles.User],
  },
];

describe('policyGuard', () => {
  let auth: AuthService;
  let restoreEnvironment: () => void;
  let loginCalls: number;

  const run = (policy: PolicyName): boolean | UrlTree =>
    TestBed.runInInjectionContext(() =>
      policyGuard(policy)(new ActivatedRouteSnapshot(), { url: '/' } as RouterStateSnapshot),
    ) as boolean | UrlTree;

  beforeEach(() => {
    restoreEnvironment = overrideEnvironment({
      keycloak: { enabled: true, url: 'http://keycloak.test' },
    });
    TestBed.configureTestingModule({ providers: [provideRouter([]), ...provideBackofficeAuth()] });
    auth = TestBed.inject(AuthService);
    loginCalls = 0;
    // L'AuthService réel sert ici ; seule `login()` est remplacée pour ne pas rediriger le navigateur.
    auth.login = () => {
      loginCalls++;
    };
  });

  afterEach(() => restoreEnvironment());

  it('Given_KeycloakDisabled_When_Activated_Then_Allows', () => {
    restoreEnvironment();
    restoreEnvironment = overrideEnvironment({ keycloak: { enabled: false } });

    expect(run(Policies.RequireAdmin)).toBe(true);
  });

  it('Given_InitError_When_Activated_Then_RedirectsHome', () => {
    auth.initError.set('broker down');

    const result = run(Policies.RequireAdmin);

    expect(result instanceof UrlTree).toBe(true);
    expect((result as UrlTree).toString()).toBe('/');
  });

  it('Given_AnonymousUser_When_Activated_Then_LoginAndBlock', () => {
    auth.authenticated.set(false);

    expect(run(Policies.RequireAdmin)).toBe(false);
    expect(loginCalls).toBe(1);
  });

  for (const { policy, allowed, denied } of POLICY_CASES) {
    for (const role of allowed) {
      it(`Given_${role}_When_${policy}_Then_Allows`, () => {
        auth.authenticated.set(true);
        auth.effectiveRoles.set([role]);

        expect(run(policy)).toBe(true);
      });
    }

    for (const role of denied) {
      it(`Given_${role}_When_${policy}_Then_RedirectsToAccessDenied`, () => {
        auth.authenticated.set(true);
        auth.effectiveRoles.set([role]);

        const result = run(policy);

        expect(result instanceof UrlTree).toBe(true);
        expect((result as UrlTree).toString()).toBe(`/access-denied?policy=${policy}`);
      });
    }
  }

  it('Given_UserWithNoRole_When_AnyPolicy_Then_RedirectsToAccessDenied', () => {
    auth.authenticated.set(true);
    auth.effectiveRoles.set([]);

    for (const { policy } of POLICY_CASES) {
      expect(run(policy) instanceof UrlTree).toBe(true);
    }
  });
});
