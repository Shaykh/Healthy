import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AuthService } from '@healthy/shared/auth';
import { provideTestTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { UserMenuComponent } from './user-menu.component';

const EN = {
  lang: { en: 'English', fr: 'Français' },
  auth: { signIn: 'Sign in', signOut: 'Sign out', signedInAs: 'Signed in as {{name}}' },
  shell: { language: 'Language', userMenu: { account: 'My account', toggle: 'Account menu' } },
};
const FR = {
  lang: { en: 'English', fr: 'Français' },
  auth: { signIn: 'Se connecter', signOut: 'Se déconnecter', signedInAs: 'Connecté en tant que {{name}}' },
  shell: { language: 'Langue', userMenu: { account: 'Mon compte', toggle: 'Menu du compte' } },
};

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

/** Retour de recette de l'itération 15 : l'identité, la langue et la déconnexion sont regroupées dans un menu déroulant de l'en-tête du portail pro. */
describe('UserMenuComponent', () => {
  let auth: FakeAuth;
  let fixture: ComponentFixture<UserMenuComponent>;
  let transloco: TranslocoService;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [provideTestTransloco({ en: EN, fr: FR }), { provide: AuthService, useValue: auth }],
    });
    transloco = TestBed.inject(TranslocoService);
    await firstValueFrom(transloco.load('en'));
    await firstValueFrom(transloco.load('fr'));
    fixture = TestBed.createComponent(UserMenuComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const trigger = (el: HTMLElement): HTMLButtonElement => el.querySelector('button.user-menu__trigger') as HTMLButtonElement;
  const open = async (el: HTMLElement): Promise<void> => {
    trigger(el).click();
    await fixture.whenStable();
  };

  beforeEach(() => {
    auth = new FakeAuth();
    localStorage.clear();
    document.documentElement.lang = 'en';
  });

  afterEach(() => localStorage.clear());

  it('Given_ASession_When_Rendered_Then_OnlyTheTriggerWithTheUserNameIsVisible', async () => {
    auth.authenticated.set(true);
    auth.preferredUsername.set('seed.pro01@recette.seneya.local');

    const el = await create();

    expect(trigger(el).textContent).toContain('seed.pro01@recette.seneya.local');
    expect(trigger(el).getAttribute('aria-expanded')).toBe('false');
    expect(trigger(el).getAttribute('aria-label')).toBe('Account menu');
    expect(el.querySelector('.user-menu__panel')).toBeNull();
    expect(el.querySelector('select')).toBeNull();
    expect(el.querySelector('.user-menu__sign-out')).toBeNull();
  });

  it('Given_ASession_When_TheMenuIsOpened_Then_IdentityLanguageAndSignOutAreGrouped', async () => {
    auth.authenticated.set(true);
    auth.preferredUsername.set('seed.pro01@recette.seneya.local');
    const el = await create();

    await open(el);

    const panel = el.querySelector('.user-menu__panel') as HTMLElement;
    expect(trigger(el).getAttribute('aria-expanded')).toBe('true');
    expect(trigger(el).getAttribute('aria-controls')).toBe(panel.id);
    expect(panel.querySelector('.user-menu__user')?.textContent).toContain('Signed in as seed.pro01@recette.seneya.local');
    expect(panel.querySelectorAll('select.user-menu__lang-select option').length).toBe(2);
    (panel.querySelector('button.user-menu__sign-out') as HTMLButtonElement).click();
    expect(auth.logout).toHaveBeenCalledOnce();
  });

  it('Given_NoSession_When_TheMenuIsOpened_Then_SignInIsOffered', async () => {
    const el = await create();

    expect(trigger(el).textContent).toContain('My account');
    await open(el);

    expect(el.querySelector('.user-menu__user')).toBeNull();
    expect(el.querySelector('.user-menu__sign-out')).toBeNull();
    (el.querySelector('button.user-menu__sign-in') as HTMLButtonElement).click();
    expect(auth.login).toHaveBeenCalledOnce();
  });

  it('Given_KeycloakDisabled_When_TheMenuIsOpened_Then_OnlyTheLanguageIsOffered', async () => {
    auth.enabled = false;
    const el = await create();

    await open(el);

    expect(el.querySelector('select.user-menu__lang-select')).not.toBeNull();
    expect(el.querySelector('.user-menu__sign-in')).toBeNull();
    expect(el.querySelector('.user-menu__sign-out')).toBeNull();
  });

  it('Given_AnOpenMenu_When_EscapeIsPressed_Then_ItClosesAndTheTriggerGetsTheFocus', async () => {
    const el = await create();
    await open(el);

    el.querySelector('.user-menu__panel')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();

    expect(el.querySelector('.user-menu__panel')).toBeNull();
    expect(trigger(el).getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(trigger(el));
  });

  it('Given_AnOpenMenu_When_ClickingOutside_Then_ItCloses', async () => {
    const el = await create();
    await open(el);

    document.body.click();
    await fixture.whenStable();

    expect(el.querySelector('.user-menu__panel')).toBeNull();
  });

  it('Given_AClosedMenu_When_EscapeIsPressedOrTheDocumentIsClicked_Then_NothingChanges', async () => {
    const el = await create();
    const focusBefore = document.activeElement;

    el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    document.body.click();
    await fixture.whenStable();

    expect(el.querySelector('.user-menu__panel')).toBeNull();
    expect(document.activeElement).toBe(focusBefore);
  });

  it('Given_AnOpenMenu_When_ClickingInsideThePanel_Then_ItStaysOpen', async () => {
    const el = await create();
    await open(el);

    (el.querySelector('.user-menu__lang-label') as HTMLElement).click();
    await fixture.whenStable();

    expect(el.querySelector('.user-menu__panel')).not.toBeNull();
  });

  it('Given_AnOpenMenu_When_ClickingTheTriggerAgain_Then_ItCloses', async () => {
    const el = await create();
    await open(el);

    await open(el);

    expect(el.querySelector('.user-menu__panel')).toBeNull();
  });

  it('Given_FrenchSelected_When_LanguageChanges_Then_TextsAreTranslatedAndPreferenceIsStored', async () => {
    const el = await create();
    await open(el);

    const select = el.querySelector('select.user-menu__lang-select') as HTMLSelectElement;
    select.value = 'fr';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(transloco.getActiveLang()).toBe('fr');
    expect(localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY)).toBe('fr');
    expect(document.documentElement.lang).toBe('fr');
    expect(el.querySelector('.user-menu__lang-label')?.textContent).toContain('Langue');
    expect(trigger(el).textContent).toContain('Mon compte');
  });

  it('Given_AnUnsupportedLanguage_When_Selected_Then_TheLanguageIsUnchanged', async () => {
    const el = await create();
    await open(el);

    const select = el.querySelector('select.user-menu__lang-select') as HTMLSelectElement;
    const option = document.createElement('option');
    option.value = 'de';
    select.appendChild(option);
    select.value = 'de';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(transloco.getActiveLang()).toBe('en');
    expect(localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY)).toBeNull();
  });
});
