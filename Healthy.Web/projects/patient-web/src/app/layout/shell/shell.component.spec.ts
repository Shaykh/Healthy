import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import { provideTestTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { NotificationWatch } from '../../core/notification-watch';
import { PatientSession } from '../../core/patient-session';
import { ShellComponent } from './shell.component';

const EN = {
  lang: { en: 'English', fr: 'Français' },
  shell: {
    logoAlt: 'Seneya, back to home',
    language: 'Language',
    footer: '© {{year}} Seneya. All rights reserved.',
    navigation: 'Main navigation',
    menu: 'Menu',
    userMenu: { account: 'My account', navigation: 'Account navigation' },
    directoryNavigation: 'Directory navigation',
    nav: { search: 'Find a professional', coverage: 'CMU coverage', favorites: 'My favorites', appointments: 'My appointments', payments: 'My payments', notifications: 'Notifications', preferences: 'Preferences', profile: 'My profile', dependents: 'My dependents', consents: 'My consents', accountDeletion: 'Delete my account' },
    deletionCancelled: { title: 'Deletion cancelled', text: 'Cancelled on {{date}}.', close: 'Close' },
    consentsWithdrawn: { title: 'Consent withdrawn', text: 'Only searching is available.', link: 'Manage my consents' },
  },
  notifications: { unreadCount: 'Unread: {{count}}' },
  breadcrumb: { navAria: 'Breadcrumb', home: 'Home' },
};
const FR = {
  lang: { en: 'English', fr: 'Français' },
  shell: { logoAlt: "Seneya, retour à l'accueil", language: 'Langue', footer: '© {{year}} Seneya. Tous droits réservés.' },
};

describe('ShellComponent', () => {
  let fixture: ComponentFixture<ShellComponent>;
  let transloco: TranslocoService;

  interface Options {
    authenticated?: boolean;
    complete?: boolean;
    cancelledAt?: string | null;
    withdrawn?: boolean;
    unread?: number;
  }

  let watch: { unread: ReturnType<typeof signal<number>>; start: ReturnType<typeof vi.fn> };
  let session: { consentsWithdrawn: ReturnType<typeof signal<boolean>>; complete: ReturnType<typeof signal<boolean>>; cancelledAt: ReturnType<typeof signal<string | null>>; ensureLoaded: ReturnType<typeof vi.fn>; dismissCancelled: ReturnType<typeof vi.fn> };

  const create = async (options: Options = {}): Promise<HTMLElement> => {
    session = {
      complete: signal(options.complete ?? false),
      consentsWithdrawn: signal(options.withdrawn ?? false),
      cancelledAt: signal(options.cancelledAt ?? null),
      ensureLoaded: vi.fn(() => Promise.resolve()),
      dismissCancelled: vi.fn(),
    };
    watch = { unread: signal(options.unread ?? 0), start: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        provideTestTransloco({ en: EN, fr: FR }),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
        { provide: PatientSession, useValue: session },
        { provide: NotificationWatch, useValue: watch },
      ],
    });
    TestBed.inject(AuthService).authenticated.set(options.authenticated ?? false);
    transloco = TestBed.inject(TranslocoService);
    await firstValueFrom(transloco.load('en'));
    await firstValueFrom(transloco.load('fr'));
    fixture = TestBed.createComponent(ShellComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.lang = 'en';
  });

  afterEach(() => localStorage.clear());

  it('Given_TheShell_When_Rendered_Then_HeaderLogoLanguageSelectorAndFooterAreDisplayed', async () => {
    const el = await create();

    const logo = el.querySelector('header img.shell__logo');
    expect(logo?.getAttribute('src')).toBe('assets/logos/seneya-logo.svg');
    expect(logo?.getAttribute('alt')).toBe('Seneya, back to home');
    expect(el.querySelector('header picture source')?.getAttribute('srcset')).toBe('assets/logos/seneya-logo-inverse.svg');
    expect(el.querySelector('header picture source')?.getAttribute('media')).toBe('(prefers-color-scheme: dark)');
    expect(el.querySelector('header a.shell__brand')?.getAttribute('href')).toBe('/');
    expect(el.querySelectorAll('select.shell__lang-select option').length).toBe(2);
    expect(el.querySelector('footer')?.textContent).toContain(`© ${new Date().getFullYear()} Seneya. All rights reserved.`);
    expect(el.querySelector('main')).not.toBeNull();
    expect(el.querySelector('header app-account-menu')).not.toBeNull();
  });

  it('Given_AnAnonymousVisitor_When_Rendered_Then_TheDirectoryNavigationOffersSearchAndCoverageOnly', async () => {
    const el = await create();

    const links = Array.from(el.querySelectorAll('nav.shell__directory-nav a')).map((a) => a.getAttribute('href'));
    expect(links).toEqual(['/search', '/coverage']);
    expect(el.querySelector('nav.shell__nav')).toBeNull();
  });

  it('Given_ASignedInPatient_When_Rendered_Then_TheFavoritesAreOffered', async () => {
    const el = await create({ authenticated: true });

    const links = Array.from(el.querySelectorAll('nav.shell__directory-nav a')).map((a) => a.getAttribute('href'));
    expect(links).toEqual(['/search', '/coverage', '/favorites']);
  });

  it('Given_FrenchSelected_When_LanguageChanges_Then_TextsAreTranslatedAndPreferenceIsStored', async () => {
    const el = await create();
    const select = el.querySelector('select.shell__lang-select') as HTMLSelectElement;

    select.value = 'fr';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(transloco.getActiveLang()).toBe('fr');
    expect(localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY)).toBe('fr');
    expect(document.documentElement.lang).toBe('fr');
    expect(el.querySelector('.shell__lang-label')?.textContent).toContain('Langue');
    expect(el.querySelector('footer')?.textContent).toContain('Tous droits réservés');
  });

  it('Given_AnUnsupportedLanguage_When_Selected_Then_TheLanguageIsUnchanged', async () => {
    const el = await create();
    const select = el.querySelector('select.shell__lang-select') as HTMLSelectElement;
    select.add(new Option('Deutsch', 'de'));

    select.value = 'de';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(transloco.getActiveLang()).toBe('en');
    expect(localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY)).toBeNull();
  });

  it('Given_ACompleteRegistration_When_Rendered_Then_TheNavigationListsTheScreensOfTheAccount', async () => {
    const el = await create({ complete: true });

    const links = (selector: string) => Array.from(el.querySelectorAll(selector)).map((a) => [a.textContent?.trim(), a.getAttribute('href')]);
    // En-tête : seulement les écrans courants ; ceux du compte sont dans le menu « Mon compte » (ANO-16-005).
    expect(links('nav.shell__nav a')).toEqual([
      ['My appointments', '/rendez-vous'],
      ['My payments', '/paiements'],
      ['Notifications', '/notifications'],
    ]);

    (el.querySelector('hy-user-menu button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(links('hy-user-menu nav a')).toEqual([
      ['My profile', '/profile'],
      ['My dependents', '/dependents'],
      ['My consents', '/consents'],
      ['Preferences', '/preferences'],
      ['Delete my account', '/account-deletion'],
    ]);
  });

  it('Given_ACompleteRegistration_When_Rendered_Then_NotificationsAreWatched', async () => {
    await create({ complete: true });
    expect(watch.start).toHaveBeenCalled();
  });

  it('Given_NoCompleteRegistration_When_Rendered_Then_NotificationsAreNotWatched', async () => {
    await create({ authenticated: true });
    expect(watch.start).not.toHaveBeenCalled();
  });

  it.each([
    [3, '3'],
    [120, '99+'],
  ])('Given_UnreadNotifications_When_Rendered_Then_TheirNumberIsOnTheLinkAndTheMenuButton (%i)', async (unread, badge) => {
    const el = await create({ complete: true, unread });

    for (const selector of ['a[href="/notifications"]', 'button.shell__menu-button']) {
      expect(el.querySelector(`${selector} .shell__badge`)?.textContent).toBe(badge);
      expect(el.querySelector(`${selector} .shell__sr-only`)?.textContent).toBe(`Unread: ${unread}`);
    }
  });

  it('Given_NothingUnread_When_Rendered_Then_NoBadge', async () => {
    expect((await create({ complete: true })).querySelector('.shell__badge')).toBeNull();
  });

  it('Given_ASignedInPatient_When_Rendered_Then_TheAccountMenuReplacesTheSignInButton', async () => {
    const el = await create({ authenticated: true });

    expect(el.querySelector('hy-user-menu')).not.toBeNull();
    expect(el.querySelector('header app-account-menu')).toBeNull();
  });

  it('Given_AnAnonymousVisitor_When_Rendered_Then_NoAccountMenu', async () => {
    expect((await create()).querySelector('hy-user-menu')).toBeNull();
  });

  it('Given_AnIncompleteRegistration_When_Rendered_Then_NoNavigationIsOffered', async () => {
    const el = await create({ complete: false });

    expect(el.querySelector('nav.shell__nav')).toBeNull();
  });

  it('Given_ASignedInPatient_When_Rendered_Then_TheAccountStateIsLoaded', async () => {
    await create({ authenticated: true });

    expect(session.ensureLoaded).toHaveBeenCalledOnce();
  });

  it('Given_NoSession_When_Rendered_Then_TheAccountStateIsNotLoaded', async () => {
    await create({ authenticated: false });

    expect(session.ensureLoaded).not.toHaveBeenCalled();
  });

  it('Given_ACancelledDeletion_When_Rendered_Then_TheBannerShowsTheDateAndCanBeDismissed', async () => {
    const el = await create({ cancelledAt: '2026-12-14T10:00:00Z' });

    expect(el.querySelector('.shell__cancelled')?.textContent).toContain('Deletion cancelled');
    expect(el.querySelector('.shell__cancelled')?.textContent).toContain('Cancelled on 2026-12-14.');

    (el.querySelector('.shell__cancelled-close') as HTMLButtonElement).click();
    expect(session.dismissCancelled).toHaveBeenCalledOnce();
  });

  it('Given_NoCancelledDeletion_When_Rendered_Then_NoBanner', async () => {
    expect((await create()).querySelector('.shell__cancelled')).toBeNull();
  });

  it('Given_WithdrawnConsents_When_Rendered_Then_TheBannerLinksToTheConsentsPage', async () => {
    const el = await create({ complete: true, withdrawn: true });

    const banner = el.querySelector('.shell__withdrawn');
    expect(banner?.textContent).toContain('Consent withdrawn');
    expect(banner?.textContent).toContain('Only searching is available.');
    expect(banner?.querySelector('a')?.getAttribute('href')).toBe('/consents');
  });

  it('Given_NoWithdrawal_When_Rendered_Then_NoWithdrawalBanner', async () => {
    expect((await create({ complete: true })).querySelector('.shell__withdrawn')).toBeNull();
  });

  describe('menu des petits écrans (ANO-16-010)', () => {
    const button = (el: HTMLElement) => el.querySelector('button.shell__menu-button') as HTMLButtonElement;
    const menu = (el: HTMLElement) => el.querySelector('#hy-shell-menu') as HTMLElement;

    it('Given_TheHeader_When_TheMenuButtonIsPressed_Then_TheNavigationOpensAndCloses', async () => {
      const el = await create({ complete: true });
      expect(button(el).textContent).toContain('Menu');
      expect(button(el).getAttribute('aria-controls')).toBe('hy-shell-menu');
      expect(button(el).getAttribute('aria-expanded')).toBe('false');
      expect(menu(el).classList.contains('shell__menu--open')).toBe(false);
      expect(menu(el).querySelectorAll('nav')).toHaveLength(2);

      button(el).click();
      await fixture.whenStable();
      expect(button(el).getAttribute('aria-expanded')).toBe('true');
      expect(menu(el).classList.contains('shell__menu--open')).toBe(true);

      button(el).click();
      await fixture.whenStable();
      expect(button(el).getAttribute('aria-expanded')).toBe('false');
    });

    it('Given_TheOpenMenu_When_EscapeIsPressed_Then_ItClosesAndTheButtonGetsTheFocus', async () => {
      const el = await create({ complete: true });
      button(el).click();
      await fixture.whenStable();

      // Le bouton est masqué au-delà de 40rem par la feuille de style : la demande de focus est observée.
      const focus = vi.spyOn(button(el), 'focus');
      menu(el).querySelector('a')?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await fixture.whenStable();

      expect(button(el).getAttribute('aria-expanded')).toBe('false');
      expect(focus).toHaveBeenCalled();
    });

    it('Given_TheClosedMenu_When_EscapeIsPressed_Then_TheFocusStays', async () => {
      const el = await create();
      el.querySelector('select')?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

      expect(document.activeElement).not.toBe(button(el));
    });

    it.each(['link', 'outside'])('Given_TheOpenMenu_When_ALinkIsFollowedOrTheUserClicksOutside_Then_ItCloses (%s)', async (where) => {
      const el = await create({ complete: true });
      button(el).click();
      await fixture.whenStable();

      (where === 'link' ? (menu(el).querySelector('a') as HTMLElement) : (el.querySelector('footer') as HTMLElement)).click();
      await fixture.whenStable();

      expect(button(el).getAttribute('aria-expanded')).toBe('false');
    });
  });
});
