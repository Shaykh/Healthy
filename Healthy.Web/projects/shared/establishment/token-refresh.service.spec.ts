import { TestBed } from '@angular/core/testing';

import { AuthService } from '@healthy/shared/auth';

import { TokenRefreshService } from './token-refresh.service';

class FakeAuth {
  lost = false;
  sessionLost(): boolean {
    return this.lost;
  }
  enabled = true;
  refreshCalls = 0;
  ready = false;
  readyAfter = 0;
  isKeycloakEnabled(): boolean {
    return this.enabled;
  }
  refreshToken(): Promise<boolean> {
    this.refreshCalls++;
    this.ready = this.refreshCalls >= this.readyAfter;
    return Promise.resolve(true);
  }
}

describe('TokenRefreshService (D7)', () => {
  let auth: FakeAuth;
  let service: TokenRefreshService;

  beforeEach(() => {
    auth = new FakeAuth();
    TestBed.configureTestingModule({ providers: [{ provide: AuthService, useValue: auth }] });
    service = TestBed.inject(TokenRefreshService);
  });

  it('Given_KeycloakDisabled_When_RefreshUntil_Then_TrueWithoutRefresh', async () => {
    auth.enabled = false;

    expect(await service.refreshUntil(() => false)).toBe(true);
    expect(auth.refreshCalls).toBe(0);
  });

  it('Given_ClaimAppearsAtTheSecondRefresh_When_RefreshUntil_Then_TrueAfterTwoForcedRefreshes', async () => {
    auth.readyAfter = 2;

    const ready = await service.refreshUntil(() => auth.ready, 1000, 1);

    expect(ready).toBe(true);
    expect(auth.refreshCalls).toBe(2);
  });

  it('Given_ClaimNeverAppears_When_RefreshUntil_Then_FalseAfterTheBoundedWait', async () => {
    const ready = await service.refreshUntil(() => false, 20, 5);

    expect(ready).toBe(false);
    expect(auth.refreshCalls).toBeGreaterThanOrEqual(2);
  });

  it('Given_TheSessionIsClosed_When_RefreshUntil_Then_FalseWithoutWaiting', async () => {
    auth.lost = true;

    expect(await service.refreshUntil(() => false, 1000, 1)).toBe(false);
    expect(auth.refreshCalls).toBe(1);
  });

  it('Given_ClaimAlreadyThere_When_RefreshUntil_Then_TrueAfterOneRefresh', async () => {
    auth.readyAfter = 1;

    expect(await service.refreshUntil(() => auth.ready)).toBe(true);
    expect(auth.refreshCalls).toBe(1);
  });
});
