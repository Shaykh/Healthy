import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getConsentRequirements, getMyPatientProfile, listMyConsents, listMyDependents, listMyFavorites, listReferentials } from '@healthy/shared/api';
import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { routes } from './app.routes';
import { FakeApi, provideFakeApi } from './testing/fake-api';
import { problem } from './testing/problem';
import { EN as FULL_EN } from './testing/translations';

const EN = {
  lang: { en: 'English', fr: 'Français' },
  shell: { logoAlt: 'Seneya', language: 'Language', footer: '© {{year}} Seneya.' },
  home: { title: 'Welcome', lead: 'Lead', soon: 'Soon' },
  notFound: { title: 'Page not found', text: 'Missing.', back: 'Back to home' },
};

describe('routes', () => {
  const navigate = async (url: string): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideTestTransloco({ en: EN }),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    harness.detectChanges();
    return harness.fixture.nativeElement as HTMLElement;
  };

  it('Given_TheRootUrl_When_Navigated_Then_TheShellDisplaysTheHomePage', async () => {
    const el = await navigate('/');

    expect(el.querySelector('hy-shell')).not.toBeNull();
    expect(el.querySelector('h1.home__title')?.textContent).toContain('Welcome');
  });

  it('Given_AnUnknownRoute_When_Navigated_Then_TheNotFoundPageIsDisplayedInTheShell', async () => {
    const el = await navigate('/does/not/exist');

    expect(el.querySelector('hy-shell')).not.toBeNull();
    expect(el.querySelector('h1.not-found__title')?.textContent).toContain('Page not found');
    expect(el.querySelector('a.not-found__link')?.getAttribute('href')).toBe('/');
    expect(el.querySelector('h1.home__title')).toBeNull();
  });
});

describe('private route without Keycloak', () => {
  it('Given_NoKeycloak_When_TheFavoritesAreOpened_Then_TheScreenLoadsInTheShell', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideTestTransloco({ en: FULL_EN }),
        provideFakeApi(new FakeApi().on(listMyFavorites, () => [])),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/favorites');
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect((harness.fixture.nativeElement as HTMLElement).querySelector('hy-favorites')).not.toBeNull();
  });
});

describe('routes with Keycloak enabled (D11)', () => {
  const navigate = async (authenticated: boolean, url = '/'): Promise<{ el: HTMLElement; login: ReturnType<typeof vi.fn> }> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideTestTransloco({ en: EN }),
        provideFakeApi(new FakeApi().on(getMyPatientProfile, () => { throw problem(404, 'patient.profile_not_found'); })),
        { provide: AUTH_CONFIG, useValue: { enabled: true, url: 'http://kc', realm: 'patients', clientId: 'healthy-patient-web' } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const auth = TestBed.inject(AuthService);
    auth.authenticated.set(authenticated);
    const login = vi.fn();
    auth.login = login;
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    await harness.fixture.whenStable();
    harness.detectChanges();
    return { el: harness.fixture.nativeElement as HTMLElement, login };
  };

  it('Given_NoSession_When_AProtectedUrlIsOpened_Then_TheGuardRedirectsToKeycloakAndNothingIsDisplayed', async () => {
    const { el, login } = await navigate(false, '/profile');

    expect(login).toHaveBeenCalledOnce();
    expect(el.querySelector('hy-shell')).toBeNull();
  });

  it('Given_NoSession_When_TheRootUrlIsOpened_Then_TheHomePageIsPublic', async () => {
    const { el, login } = await navigate(false);

    expect(login).not.toHaveBeenCalled();
    expect(el.querySelector('hy-shell')).not.toBeNull();
    expect(el.querySelector('h1.home__title')?.textContent).toContain('Welcome');
  });

  it.each([
    ['/search', 'hy-search'],
    ['/directory/professionals/p-1', 'hy-professional-profile'],
    ['/directory/establishments/e-1', 'hy-establishment-profile'],
    ['/coverage', 'hy-cmu-coverage'],
  ])('Given_NoSession_When_APublicDirectoryUrlIsOpened_Then_NoLoginIsRequired (%s)', async (url, selector) => {
    const { el, login } = await navigate(false, url);

    expect(login).not.toHaveBeenCalled();
    expect(el.querySelector('hy-shell')).not.toBeNull();
    expect(el.querySelector(selector)).not.toBeNull();
  });

  it.each(['/favorites', '/profile', '/dependents', '/consents', '/account-deletion', '/onboarding/profile'])(
    'Given_NoSession_When_APrivateUrlIsOpened_Then_TheLoginIsRequestedBackToThatUrl (%s)',
    async (url) => {
      const { login } = await navigate(false, url);

      expect(login).toHaveBeenCalledWith(url);
    },
  );

  it('Given_ASessionWithoutProfile_When_TheRootUrlIsOpened_Then_TheHomePageRemindsToFinishTheRegistration', async () => {
    const { el, login } = await navigate(true);

    expect(login).not.toHaveBeenCalled();
    expect(el.querySelector('hy-shell')).not.toBeNull();
    expect(el.querySelector('h1.home__title')?.textContent).toContain('Welcome');
    expect(el.querySelector('section.home__pending')).not.toBeNull();
    expect(el.querySelector('a.home__continue')?.getAttribute('href')).toBe('/onboarding/profile');
  });
});

describe('registration flow routing (D4, D11)', () => {
  let profile: 'none' | { id: string };
  let consentsComplete: boolean;

  const navigate = async (url: string): Promise<{ el: HTMLElement; harness: RouterTestingHarness }> => {
    const api = new FakeApi()
      .on(getMyPatientProfile, () => {
        if (profile === 'none') {
          throw problem(404, 'patient.profile_not_found');
        }
        return profile;
      })
      .on(listMyConsents, () => ({ patientId: 'p-1', consentsComplete, items: [] }))
      .on(getConsentRequirements, () => ({ items: [{ kind: 'terms_of_use', version: '2026-12', text: 'Terms', required: true }] }))
      .on(listMyDependents, () => [])
      .on(listReferentials, () => []);
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideTestTransloco({ en: FULL_EN }),
        provideFakeApi(api),
        { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    await harness.fixture.whenStable();
    harness.detectChanges();
    return { el: harness.fixture.nativeElement as HTMLElement, harness };
  };

  beforeEach(() => {
    profile = 'none';
    consentsComplete = false;
  });

  it('Given_NoProfile_When_OpeningTheProfileScreen_Then_TheProfileStepOfTheRegistrationIsShown', async () => {
    const { el, harness } = await navigate('/profile');

    expect(harness.routeNativeElement?.querySelector('hy-onboarding-profile')).not.toBeNull();
    expect(el.querySelector('nav.shell__nav')).toBeNull();
  });

  it('Given_NoProfile_When_OpeningTheOnboardingRoot_Then_RedirectedToTheProfileStep', async () => {
    const { harness } = await navigate('/onboarding');

    expect(harness.routeNativeElement?.querySelector('hy-onboarding-profile')).not.toBeNull();
  });

  it('Given_AProfileWithoutConsents_When_OpeningTheDependentsScreen_Then_TheConsentsStepIsShownWithTheTexts', async () => {
    profile = { id: 'p-1' };

    const { harness } = await navigate('/dependents');

    expect(harness.routeNativeElement?.querySelector('hy-onboarding-consents')).not.toBeNull();
    expect(harness.routeNativeElement?.textContent).toContain('Terms');
  });

  it('Given_ACompleteRegistration_When_OpeningTheConsentsAndDeletionScreens_Then_TheyOpenWithTheNavigation', async () => {
    profile = { id: 'p-1' };
    consentsComplete = true;

    const { el, harness } = await navigate('/consents');
    expect(harness.routeNativeElement?.querySelector('hy-consents')).not.toBeNull();
    expect(el.querySelectorAll('nav.shell__nav a').length).toBe(2);
    expect(el.querySelector('hy-user-menu')).not.toBeNull();

    await harness.navigateByUrl('/account-deletion');
    expect(harness.routeNativeElement?.querySelector('hy-account-deletion')).not.toBeNull();
    await harness.navigateByUrl('/onboarding/consents');
    expect(harness.routeNativeElement?.querySelector('hy-onboarding-consents')).toBeNull();
  });
});

describe('routes de la réservation (itération 16)', () => {
  it('Given_TheReservedRoutes_When_Loaded_Then_EachScreenComponentIsProvided', async () => {
    const reserved = routes[0].children?.find((route) => route.path === '' && route.canActivate);
    const screens = (reserved?.children ?? []).filter((route) => route.loadComponent);

    const loaded = await Promise.all(screens.map((route) => route.loadComponent?.() as Promise<unknown>));

    expect(loaded.every((component) => typeof component === 'function')).toBe(true);
    expect(loaded.length).toBeGreaterThanOrEqual(6);
  });

  it.each([
    ['rendez-vous', false],
    ['rendez-vous/reserver', false],
    ['rendez-vous/offre/:offerId', false],
    ['rendez-vous/:id', false],
    ['notifications', false],
    ['preferences', false],
  ])('Given_TheRoutes_When_Read_Then_%s_IsReservedToARegisteredPatient', (path) => {
    const reserved = routes[0].children?.find((route) => route.path === '' && route.canActivate);
    const child = reserved?.children?.find((route) => route.path === path);

    expect(child?.canActivate).toHaveLength(1);
    expect(child?.data?.['breadcrumb']).toBeTruthy();
  });

  it('Given_TheRoutes_When_Read_Then_TheFixedPathsPrecedeTheIdentifier', () => {
    const paths = routes[0].children?.find((route) => route.path === '' && route.canActivate)?.children?.map((route) => route.path) ?? [];

    expect(paths.indexOf('rendez-vous/reserver')).toBeLessThan(paths.indexOf('rendez-vous/:id'));
  });
});
