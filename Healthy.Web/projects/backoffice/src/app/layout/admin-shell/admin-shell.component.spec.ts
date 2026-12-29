import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AuthService } from '@healthy/shared/auth';
import { provideTestTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { AdminShellComponent } from './admin-shell.component';

const EN = {
  lang: { en: 'English', fr: 'Français' },
  shell: {
    navAria: 'Main navigation',
    brandTitle: 'Seneya',
    brandSub: 'Admin',
    logoAlt: 'Seneya',
    navDashboard: 'Dashboard',
    navPatients: 'Patients',
    navStaff: 'Staff',
    navVerifications: 'Verifications',
    navSuspensions: 'Suspensions',
    navReferentials: 'Referentials',
    navSupport: 'Support',
    authBannerStrong: 'Sign-in unavailable.',
    authBannerHint: 'Check Keycloak',
    heading: 'System administration',
    signOut: 'Sign out',
    signIn: 'Sign in',
    language: 'Language',
  },
  breadcrumb: { navAria: 'Breadcrumb', home: 'Home' },
};
const FR = { ...EN, shell: { ...EN.shell, heading: 'Administration du système', signIn: 'Se connecter' } };

/** Faux AuthService : état piloté par les tests (D2 : faux objet simple). */
class FakeAuth {
  enabled = false;
  allowed = true;
  /** Politiques satisfaites ; `null` : toutes ou aucune selon `allowed`. */
  policies: string[] | null = null;
  readonly authenticated = signal(false);
  readonly preferredUsername = signal<string | null>(null);
  readonly initError = signal<string | null>(null);
  loginCalls = 0;
  logoutCalls = 0;
  isKeycloakEnabled(): boolean {
    return this.enabled;
  }
  satisfiesPolicy(policy: string): boolean {
    return this.policies ? this.policies.includes(policy) : this.allowed;
  }
  login(): void {
    this.loginCalls++;
  }
  logout(): void {
    this.logoutCalls++;
  }
}

describe('AdminShellComponent (zoneless)', () => {
  let auth: FakeAuth;
  let fixture: ComponentFixture<AdminShellComponent>;
  let component: AdminShellComponent;
  let transloco: TranslocoService;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN, fr: FR }),
        { provide: AuthService, useValue: auth },
      ],
    });
    transloco = TestBed.inject(TranslocoService);
    await firstValueFrom(transloco.load('en'));
    fixture = TestBed.createComponent(AdminShellComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const links = (el: HTMLElement): string[] =>
    Array.from(el.querySelectorAll('nav.shell__nav a')).map((a) => a.getAttribute('href') ?? '');

  beforeEach(() => {
    auth = new FakeAuth();
    localStorage.removeItem(TRANSLATION_STORAGE_LANG_KEY);
  });

  afterEach(() => {
    localStorage.removeItem(TRANSLATION_STORAGE_LANG_KEY);
    document.documentElement.lang = 'en';
  });

  it('Given_KeycloakDisabled_When_Rendered_Then_AllNavigationLinks', async () => {
    const el = await create();

    expect(links(el)).toEqual([
      '/',
      '/patients',
      '/staff',
      '/verifications',
      '/suspensions',
      '/referentials',
      '/coverage',
      '/payments',
      '/support',
    ]);
    expect(el.querySelector('.shell__auth-btn')).toBeNull();
  });

  it('Given_Shell_When_Rendered_Then_SeneyaLogoPublishedByTheCharteWithDarkVariant', async () => {
    const el = await create();

    const img = el.querySelector('img.shell__logo');
    expect(img?.getAttribute('src')).toBe('assets/logos/seneya-logo.svg');
    expect(img?.getAttribute('alt')).toBe('Seneya');
    const dark = el.querySelector('picture source');
    expect(dark?.getAttribute('srcset')).toBe('assets/logos/seneya-logo-inverse.svg');
    expect(dark?.getAttribute('media')).toBe('(prefers-color-scheme: dark)');
  });

  it('Given_UserWithoutPolicy_When_Rendered_Then_OnlyDashboardLink', async () => {
    auth.enabled = true;
    auth.allowed = false;

    const el = await create();

    expect(links(el)).toEqual(['/']);
    expect(component.canAccessPatients()).toBe(false);
    expect(component.canAccessStaff()).toBe(false);
  });

  it.each([
    [['RequireVerifier'], ['/', '/verifications']],
    [['RequirePlatformAdmin'], ['/', '/suspensions', '/referentials', '/coverage', '/payments']],
    [['RequireSupport'], ['/', '/support']],
    [['RequireVerifier', 'RequirePlatformAdmin', 'RequireSupport'], ['/', '/verifications', '/suspensions', '/referentials', '/coverage', '/payments', '/support']],
  ])('Given_PlatformPolicies_When_Rendered_Then_OnlyTheirMenus', async (policies, expected) => {
    auth.enabled = true;
    auth.policies = policies;

    const el = await create();

    expect(links(el)).toEqual(expected);
  });

  it('Given_Anonymous_When_SignInClicked_Then_LoginCalled', async () => {
    auth.enabled = true;
    const el = await create();

    (el.querySelector('button.shell__auth-btn') as HTMLButtonElement).click();

    expect(auth.loginCalls).toBe(1);
    expect(el.textContent).toContain('Sign in');
  });

  it('Given_SessionOpened_When_SignalChanges_Then_UsernameAndSignOutAppearWithoutManualChangeDetection', async () => {
    auth.enabled = true;
    const el = await create();
    expect(el.querySelector('[data-testid="user-display"]')).toBeNull();

    auth.authenticated.set(true);
    auth.preferredUsername.set('e2e-admin');
    await fixture.whenStable();

    expect(el.querySelector('[data-testid="user-display"]')?.textContent?.trim()).toBe('e2e-admin');
    (el.querySelector('button.shell__auth-btn') as HTMLButtonElement).click();
    expect(auth.logoutCalls).toBe(1);
  });

  it('Given_InitError_When_Set_Then_AuthBannerShownAsAlert', async () => {
    auth.enabled = true;
    const el = await create();

    auth.initError.set('broker down');
    await fixture.whenStable();

    const banner = el.querySelector('.shell__auth-banner');
    expect(banner?.getAttribute('role')).toBe('alert');
    expect(banner?.textContent).toContain('broker down');
  });

  it('Given_LanguageSelect_When_ChangedToFrench_Then_LanguagePersistedAndViewRetranslated', async () => {
    const el = await create();
    expect(el.querySelector('h1.shell__heading')?.textContent).toContain('System administration');

    const select = el.querySelector('select.shell__lang-select') as HTMLSelectElement;
    select.value = 'fr';
    select.dispatchEvent(new Event('change'));
    await firstValueFrom(transloco.load('fr'));
    await fixture.whenStable();

    expect(localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY)).toBe('fr');
    expect(document.documentElement.lang).toBe('fr');
    expect(transloco.getActiveLang()).toBe('fr');
    expect(el.querySelector('h1.shell__heading')?.textContent).toContain('Administration du système');
  });

  it('Given_UnsupportedValue_When_LanguageChanged_Then_Ignored', async () => {
    const el = await create();

    component.onLangChange({ target: { value: 'de' } } as unknown as Event);
    await fixture.whenStable();

    expect(transloco.getActiveLang()).toBe('en');
    expect(localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY)).toBeNull();
    expect(el.querySelector('h1.shell__heading')?.textContent).toContain('System administration');
  });
});
