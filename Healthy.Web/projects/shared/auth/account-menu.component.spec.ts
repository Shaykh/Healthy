import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { provideTestTransloco } from '@healthy/shared/i18n';

import { AccountMenuComponent } from './account-menu.component';
import { AuthService } from './auth.service';

const EN = { auth: { signIn: 'Sign in', signOut: 'Sign out', signedInAs: 'Signed in as {{name}}' } };

class FakeAuth {
  enabled = true;
  readonly authenticated = signal(false);
  readonly preferredUsername = signal<string | null>(null);
  login = vi.fn();
  logout = vi.fn();
  isKeycloakEnabled(): boolean {
    return this.enabled;
  }
}

describe('AccountMenuComponent', () => {
  let auth: FakeAuth;
  let fixture: ComponentFixture<AccountMenuComponent>;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [provideTestTransloco({ en: EN }), { provide: AuthService, useValue: auth }],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(AccountMenuComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => (auth = new FakeAuth()));

  it('Given_KeycloakDisabled_When_Rendered_Then_NothingIsDisplayed', async () => {
    auth.enabled = false;

    const el = await create();

    expect(el.querySelector('button')).toBeNull();
    expect(el.textContent?.trim()).toBe('');
  });

  it('Given_NoSession_When_SignInIsClicked_Then_LoginIsCalled', async () => {
    const el = await create();

    const button = el.querySelector('button.account-menu__sign-in') as HTMLButtonElement;
    expect(button.textContent).toContain('Sign in');
    button.click();

    expect(auth.login).toHaveBeenCalledOnce();
  });

  it('Given_ASession_When_Rendered_Then_TheUserNameAndSignOutAreDisplayed', async () => {
    auth.authenticated.set(true);
    auth.preferredUsername.set('+2250700000000');

    const el = await create();

    expect(el.querySelector('.account-menu__user')?.textContent).toContain('Signed in as +2250700000000');
    const button = el.querySelector('button.account-menu__sign-out') as HTMLButtonElement;
    button.click();
    expect(auth.logout).toHaveBeenCalledOnce();
    expect(el.querySelector('.account-menu__sign-in')).toBeNull();
  });

  it('Given_ASessionWithoutUserName_When_Rendered_Then_OnlySignOutIsDisplayed', async () => {
    auth.authenticated.set(true);

    const el = await create();

    expect(el.querySelector('.account-menu__user')).toBeNull();
    expect(el.querySelector('.account-menu__sign-out')).not.toBeNull();
  });
});
