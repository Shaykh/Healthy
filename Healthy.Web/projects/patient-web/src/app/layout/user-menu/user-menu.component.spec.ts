import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AuthService } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { PatientSession } from '../../core/patient-session';
import { UserMenuComponent } from './user-menu.component';

const EN = {
  auth: { signOut: 'Sign out', signedInAs: 'Signed in: {{name}}' },
  shell: {
    userMenu: { account: 'My account', navigation: 'Account navigation' },
    nav: { preferences: 'Preferences', profile: 'My profile', dependents: 'My dependents', consents: 'My consents', accountDeletion: 'Delete my account' },
  },
};

/** Retour de recette de l'itération 16 (ANO-16-005) : les écrans du compte et la déconnexion sont regroupés dans un menu de l'en-tête. */
describe('UserMenuComponent', () => {
  let fixture: ComponentFixture<UserMenuComponent>;
  const logout = vi.fn();

  const create = async (options: { complete?: boolean; authenticated?: boolean } = {}): Promise<HTMLElement> => {
    logout.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        provideTestTransloco({ en: EN }),
        { provide: AuthService, useValue: { authenticated: signal(options.authenticated ?? true), preferredUsername: signal('+2250700000001'), logout } },
        { provide: PatientSession, useValue: { complete: signal(options.complete ?? true) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(UserMenuComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const trigger = (el: HTMLElement): HTMLButtonElement => el.querySelector('button.user-menu__trigger') as HTMLButtonElement;
  const open = async (el: HTMLElement): Promise<void> => {
    trigger(el).click();
    await fixture.whenStable();
  };

  it('Given_ASession_When_Rendered_Then_OnlyTheTriggerIsVisibleWithoutThePhoneNumber', async () => {
    const el = await create();

    expect(trigger(el).textContent).toContain('My account');
    expect(trigger(el).getAttribute('aria-expanded')).toBe('false');
    expect(el.querySelector('.user-menu__panel')).toBeNull();
    expect(el.textContent).not.toContain('+2250700000001');
  });

  it('Given_ACompleteRegistration_When_TheMenuIsOpened_Then_TheAccountScreensAndSignOutAreGrouped', async () => {
    const el = await create();

    await open(el);

    const panel = el.querySelector('.user-menu__panel') as HTMLElement;
    expect(trigger(el).getAttribute('aria-expanded')).toBe('true');
    expect(trigger(el).getAttribute('aria-controls')).toBe(panel.id);
    expect(panel.querySelector('.user-menu__user')?.textContent).toContain('Signed in: +2250700000001');
    expect(Array.from(panel.querySelectorAll('nav a')).map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['My profile', '/profile'],
      ['My dependents', '/dependents'],
      ['My consents', '/consents'],
      ['Preferences', '/preferences'],
      ['Delete my account', '/account-deletion'],
    ]);
    (panel.querySelector('button.user-menu__sign-out') as HTMLButtonElement).click();
    expect(logout).toHaveBeenCalledOnce();
  });

  it('Given_AnIncompleteRegistration_When_TheMenuIsOpened_Then_OnlySignOutIsOffered', async () => {
    const el = await create({ complete: false });

    await open(el);

    expect(el.querySelector('.user-menu__panel nav')).toBeNull();
    expect(el.querySelector('.user-menu__sign-out')).not.toBeNull();
  });

  it('Given_NoIdentityProvider_When_TheMenuIsOpened_Then_NeitherIdentityNorSignOutIsOffered', async () => {
    const el = await create({ authenticated: false });

    await open(el);

    expect(el.querySelector('.user-menu__user')).toBeNull();
    expect(el.querySelector('.user-menu__sign-out')).toBeNull();
    expect(el.querySelectorAll('.user-menu__panel nav a').length).toBe(5);
  });

  it('Given_AnOpenMenu_When_ALinkIsFollowed_Then_ItCloses', async () => {
    const el = await create();
    await open(el);
    const link = el.querySelector('.user-menu__panel nav a') as HTMLAnchorElement;

    link.click();
    await fixture.whenStable();

    expect(el.querySelector('.user-menu__panel')).toBeNull();
  });

  it('Given_AnOpenMenu_When_EscapeIsPressed_Then_ItClosesAndTheTriggerGetsTheFocus', async () => {
    const el = await create();
    await open(el);

    el.querySelector('.user-menu__panel')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();

    expect(el.querySelector('.user-menu__panel')).toBeNull();
    expect(document.activeElement).toBe(trigger(el));
  });

  it('Given_AClosedMenu_When_EscapeIsPressed_Then_TheFocusDoesNotMove', async () => {
    const el = await create();
    const before = document.activeElement;

    el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    document.body.click();
    await fixture.whenStable();

    expect(document.activeElement).toBe(before);
  });

  it('Given_AnOpenMenu_When_ClickingInsideThenOutside_Then_OnlyTheOutsideClickClosesIt', async () => {
    const el = await create();
    await open(el);

    (el.querySelector('.user-menu__user') as HTMLElement).click();
    await fixture.whenStable();
    expect(el.querySelector('.user-menu__panel')).not.toBeNull();

    document.body.click();
    await fixture.whenStable();
    expect(el.querySelector('.user-menu__panel')).toBeNull();
  });
});
