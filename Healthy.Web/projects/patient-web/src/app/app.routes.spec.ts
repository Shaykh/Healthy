import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { routes } from './app.routes';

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

describe('routes with Keycloak enabled (D11)', () => {
  const navigate = async (authenticated: boolean): Promise<{ el: HTMLElement; login: ReturnType<typeof vi.fn> }> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideTestTransloco({ en: EN }),
        { provide: AUTH_CONFIG, useValue: { enabled: true, url: 'http://kc', realm: 'patients', clientId: 'healthy-patient-web' } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const auth = TestBed.inject(AuthService);
    auth.authenticated.set(authenticated);
    const login = vi.fn();
    auth.login = login;
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/');
    harness.detectChanges();
    return { el: harness.fixture.nativeElement as HTMLElement, login };
  };

  it('Given_NoSession_When_TheRootUrlIsOpened_Then_TheGuardRedirectsToKeycloakAndNothingIsDisplayed', async () => {
    const { el, login } = await navigate(false);

    expect(login).toHaveBeenCalledOnce();
    expect(el.querySelector('hy-shell')).toBeNull();
  });

  it('Given_ASession_When_TheRootUrlIsOpened_Then_TheHomePageIsDisplayed', async () => {
    const { el, login } = await navigate(true);

    expect(login).not.toHaveBeenCalled();
    expect(el.querySelector('hy-shell')).not.toBeNull();
    expect(el.querySelector('h1.home__title')?.textContent).toContain('Welcome');
    expect(el.querySelector('section.home__pending')).not.toBeNull();
  });
});
