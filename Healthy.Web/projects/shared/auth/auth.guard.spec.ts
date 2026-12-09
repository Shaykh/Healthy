import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot } from '@angular/router';

import { authGuard } from './auth.guard';
import { AuthService } from './auth.service';

/** Faux AuthService : état piloté par les tests, appels à `login()` comptés. */
class FakeAuthService {
  enabled = true;
  initErrorValue: string | null = null;
  loggedIn = false;
  loginCalls = 0;

  isKeycloakEnabled(): boolean {
    return this.enabled;
  }
  initError(): string | null {
    return this.initErrorValue;
  }
  isLoggedIn(): boolean {
    return this.loggedIn;
  }
  loginPath: string | undefined;
  login(path?: string): void {
    this.loginPath = path;
    this.loginCalls++;
  }
}

describe('authGuard', () => {
  let auth: FakeAuthService;

  const run = (): unknown =>
    TestBed.runInInjectionContext(() =>
      authGuard(new ActivatedRouteSnapshot(), { url: '/' } as RouterStateSnapshot),
    );

  beforeEach(() => {
    auth = new FakeAuthService();
    TestBed.configureTestingModule({ providers: [{ provide: AuthService, useValue: auth }] });
  });

  it('Given_KeycloakDisabled_When_Activated_Then_AllowsWithoutLogin', () => {
    auth.enabled = false;

    expect(run()).toBe(true);
    expect(auth.loginCalls).toBe(0);
  });

  it('Given_InitError_When_Activated_Then_AllowsWithoutLogin', () => {
    auth.initErrorValue = 'broker down';

    expect(run()).toBe(true);
    expect(auth.loginCalls).toBe(0);
  });

  it('Given_LoggedInUser_When_Activated_Then_Allows', () => {
    auth.loggedIn = true;

    expect(run()).toBe(true);
    expect(auth.loginCalls).toBe(0);
  });

  it('Given_AnonymousUser_When_Activated_Then_RedirectsToLoginAndBlocks', () => {
    expect(run()).toBe(false);
    expect(auth.loginCalls).toBe(1);
    expect(auth.loginPath).toBe('/');
  });

  it('Given_AnonymousUserOnAnInvitationLink_When_Activated_Then_LoginReturnsToTheLink', () => {
    const result = TestBed.runInInjectionContext(() =>
      authGuard(new ActivatedRouteSnapshot(), { url: '/invitation/tok' } as RouterStateSnapshot),
    );

    expect(result).toBe(false);
    expect(auth.loginPath).toBe('/invitation/tok');
  });
});
