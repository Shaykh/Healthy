import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { ShellComponent } from './shell.component';

@Component({ template: '' })
class BlankComponent {}

const EN = {
  sessionClosed: { message: 'Sign in again to continue.', signIn: 'Sign in again' },
  lang: { en: 'English', fr: 'Français' },
  shell: {
    logoAlt: 'Seneya, back to home',
    language: 'Language',
    footer: '© {{year}} Seneya. All rights reserved.',
    userMenu: { account: 'My account', toggle: 'Account menu' },
  },
};
const FR = {
  lang: { en: 'English', fr: 'Français' },
  shell: {
    logoAlt: "Seneya, retour à l'accueil",
    language: 'Langue',
    footer: '© {{year}} Seneya. Tous droits réservés.',
    userMenu: { account: 'Mon compte', toggle: 'Menu du compte' },
  },
};

describe('ShellComponent', () => {
  let fixture: ComponentFixture<ShellComponent>;
  let transloco: TranslocoService;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', component: BlankComponent }]),
        provideTestTransloco({ en: EN, fr: FR }),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
      ],
    });
    transloco = TestBed.inject(TranslocoService);
    await firstValueFrom(transloco.load('en'));
    await firstValueFrom(transloco.load('fr'));
    fixture = TestBed.createComponent(ShellComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  /** Le sélecteur de langue est dans le menu utilisateur (retour de recette de l'itération 15) : il faut d'abord l'ouvrir. */
  const languageSelect = async (el: HTMLElement): Promise<HTMLSelectElement> => {
    (el.querySelector('header button.user-menu__trigger') as HTMLButtonElement).click();
    await fixture.whenStable();
    return el.querySelector('select.user-menu__lang-select') as HTMLSelectElement;
  };

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.lang = 'en';
  });

  afterEach(() => localStorage.clear());

  it('Given_TheShell_When_Rendered_Then_HeaderLogoUserMenuAndFooterAreDisplayed', async () => {
    const el = await create();

    const logo = el.querySelector('header img.shell__logo');
    expect(logo?.getAttribute('src')).toBe('assets/logos/seneya-logo.svg');
    expect(logo?.getAttribute('alt')).toBe('Seneya, back to home');
    expect(el.querySelector('header picture source')?.getAttribute('srcset')).toBe('assets/logos/seneya-logo-inverse.svg');
    expect(el.querySelector('header picture source')?.getAttribute('media')).toBe('(prefers-color-scheme: dark)');
    expect(el.querySelector('header a.shell__brand')?.getAttribute('href')).toBe('/');
    expect(el.querySelector('header select')).toBeNull();
    expect(el.querySelector('footer')?.textContent).toContain(`© ${new Date().getFullYear()} Seneya. All rights reserved.`);
    expect(el.querySelector('main')).not.toBeNull();
    expect(el.querySelector('header app-account-menu')).toBeNull();
    expect(el.querySelector('header hy-user-menu')).not.toBeNull();
    expect(el.querySelector('header app-establishment-selector')).not.toBeNull();
    expect(el.querySelector('main hy-route-breadcrumb')).not.toBeNull();
  });

  // POL-162 : « Paiements » est réservé à la facturation et à l'administration de l'établissement actif.
  it.each([
    [['establishment_billing'], true],
    [['establishment_admin'], true],
    [['secretary', 'practitioner'], false],
  ])('Given_TheRoles_When_Rendered_Then_ThePaymentsLinkFollowsThem (%s)', async (roles, visible) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', component: BlankComponent }]),
        provideTestTransloco({ en: EN, fr: FR }),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
      ],
    });
    const auth = TestBed.inject(AuthService);
    vi.spyOn(auth, 'isKeycloakEnabled').mockReturnValue(true);
    vi.spyOn(auth, 'establishments').mockReturnValue([{ id: 'e1', roles }] as never);
    TestBed.inject(ActiveEstablishmentService).set('e1');
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const rendered = TestBed.createComponent(ShellComponent);
    await rendered.whenStable();

    expect(!!(rendered.nativeElement as HTMLElement).querySelector('a[href="/payments"]')).toBe(visible);
    sessionStorage.clear();
  });

  it('Given_AnOpenSession_When_Rendered_Then_NoSessionClosedNotice', async () => {
    const el = await create();

    expect(el.querySelector('.shell__session-closed')).toBeNull();
  });

  it('Given_TheSessionIsClosed_When_SigningInAgain_Then_LoginReturnsToTheCurrentPage', async () => {
    const el = await create();
    const auth = TestBed.inject(AuthService);
    const login = vi.spyOn(auth, 'login').mockImplementation(() => undefined);
    await TestBed.inject(Router).navigateByUrl('/invitation/tok-1');

    auth.sessionLost.set(true);
    await fixture.whenStable();

    expect(el.querySelector('.shell__session-closed')?.textContent).toContain('Sign in again to continue.');
    expect(login).not.toHaveBeenCalled();
    (el.querySelector('.shell__sign-in') as HTMLButtonElement).click();
    expect(login).toHaveBeenCalledExactlyOnceWith('/invitation/tok-1');
  });

  it('Given_FrenchSelected_When_LanguageChanges_Then_TextsAreTranslatedAndPreferenceIsStored', async () => {
    const el = await create();
    const select = await languageSelect(el);

    select.value = 'fr';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(transloco.getActiveLang()).toBe('fr');
    expect(localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY)).toBe('fr');
    expect(document.documentElement.lang).toBe('fr');
    expect(el.querySelector('.user-menu__lang-label')?.textContent).toContain('Langue');
    expect(el.querySelector('footer')?.textContent).toContain('Tous droits réservés');
  });

  it('Given_AnUnsupportedLanguage_When_Selected_Then_TheLanguageIsUnchanged', async () => {
    const el = await create();
    const select = await languageSelect(el);
    select.add(new Option('Deutsch', 'de'));

    select.value = 'de';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(transloco.getActiveLang()).toBe('en');
    expect(localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY)).toBeNull();
  });
});
