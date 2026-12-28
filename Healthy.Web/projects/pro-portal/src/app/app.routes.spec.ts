import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import {
  getAgenda,
  getEstablishment,
  getEstablishmentSettings,
  getInvitation,
  getMyProfessionalProfile,
  listActs,
  listAvailabilityRules,
  listEstablishmentPayments,
  listMembers,
  listReferentials,
  listSites,
  listVerificationDocuments,
} from '@healthy/shared/api';
import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, EstablishmentNamesService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { routes } from './app.routes';
import { FakeApi, provideFakeApi } from './testing/fake-api';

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
    expect(el.querySelector('h1')?.textContent).toContain('Welcome');
  });

  it('Given_AnUnknownRoute_When_Navigated_Then_TheNotFoundPageIsDisplayedInTheShell', async () => {
    const el = await navigate('/does/not/exist');

    expect(el.querySelector('hy-shell')).not.toBeNull();
    expect(el.querySelector('h1')?.textContent).toContain('Page not found');
    expect(el.querySelector('a.not-found__link')?.getAttribute('href')).toBe('/');
    expect(el.querySelector('section.home')).toBeNull();
  });
});

describe('routes with Keycloak enabled (D11)', () => {
  const navigate = async (authenticated: boolean): Promise<{ el: HTMLElement; login: ReturnType<typeof vi.fn> }> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideTestTransloco({ en: EN }),
        { provide: AUTH_CONFIG, useValue: { enabled: true, url: 'http://kc', realm: 'professionals', clientId: 'healthy-pro-web' } },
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
    expect(el.querySelector('h1')?.textContent).toContain('Welcome');
  });
});

describe('routes of the professional screens (D16)', () => {
  const ID = '11111111-1111-4111-8111-111111111111';

  const navigate = async (url: string, roles: string[]): Promise<{ el: HTMLElement; harness: RouterTestingHarness }> => {
    sessionStorage.clear();
    const api = new FakeApi()
      .on(getMyProfessionalProfile, () => ({ id: 'p1', firstName: 'Awa', lastName: 'T', profession: 'nurse', verificationStatus: 'draft' }))
      .on(listReferentials, () => [])
      .on(getEstablishment, () => ({ id: ID, name: 'Clinique', kind: 'clinic', status: 'draft' }))
      .on(listSites, () => [])
      .on(listVerificationDocuments, () => [])
      .on(listMembers, () => [])
      .on(listActs, () => [])
      .on(getEstablishmentSettings, () => ({}))
      .on(getAgenda, () => ({ from: '', to: '', availability: [], blocks: [], appointments: [] }))
      .on(listAvailabilityRules, () => [])
      .on(listEstablishmentPayments, () => ({ items: [], page: 1, pageSize: 20, totalCount: 0 }))
      .on(getInvitation, () => ({ id: 'm1', roles: ['secretary'], status: 'invited' }));
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        { provide: EstablishmentNamesService, useValue: { load: () => Promise.resolve(), nameOf: (id: string) => id, summaries: () => [] } },
        { provide: AUTH_CONFIG, useValue: { enabled: true, url: 'http://kc', realm: 'professionals', clientId: 'healthy-pro-web' } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const auth = TestBed.inject(AuthService);
    auth.authenticated.set(true);
    auth.establishments.set([{ id: ID, roles }]);
    TestBed.inject(ActiveEstablishmentService).set(ID);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    await harness.fixture.whenStable();
    harness.detectChanges();
    return { el: harness.fixture.nativeElement as HTMLElement, harness };
  };

  afterEach(() => sessionStorage.clear());

  it.each([
    ['/profile', 'hy-profile'],
    // RCT-12-15 : un membre sans le rôle d'administrateur (ici `secretary`) voit la vue de membre, et non plus la vue
    // d'administration dont les lectures lui sont refusées (POL-111) ; la vue d'administration est vérifiée ci-dessous.
    ['/establishment', 'hy-establishment-member'],
    ['/invitation/tok', 'hy-invitation'],
  ])('Given_%s_When_Navigated_Then_TheScreenIsDisplayed', async (url, selector) => {
    const { el } = await navigate(url, ['secretary']);

    expect(el.querySelector(selector)).not.toBeNull();
  });

  // POL-162 : « Paiements ».
  it.each(['establishment_billing', 'establishment_admin'])('Given_%s_When_PaymentsIsOpened_Then_TheScreenIsDisplayed', async (role) => {
    const { el } = await navigate('/payments', [role]);

    expect(el.querySelector('hy-payments')).not.toBeNull();
  });

  it.each(['secretary', 'practitioner'])('Given_%s_When_PaymentsIsOpened_Then_RedirectedToMyEstablishment', async (role) => {
    await navigate('/payments', [role]);

    expect(TestBed.inject(Router).url).toBe('/establishment');
  });

  it.each(['members', 'acts', 'settings'])('Given_AnEstablishmentAdmin_When_%sIsOpened_Then_TheScreenIsDisplayed', async (screen) => {
    const { el } = await navigate(`/establishment/${screen}`, ['establishment_admin']);

    expect(el.querySelector(`hy-${screen}`)).not.toBeNull();
  });

  it('Given_AnEstablishmentAdmin_When_MyEstablishmentIsOpened_Then_TheAdministrationViewIsDisplayed', async () => {
    const { el } = await navigate('/establishment', ['establishment_admin']);

    expect(el.querySelector('hy-establishment')).not.toBeNull();
    expect(el.querySelector('hy-establishment-member')).toBeNull();
  });

  it('Given_APractitionerWhoIsNotAdmin_When_ActsIsOpened_Then_TheScreenIsDisplayed', async () => {
    const { el } = await navigate('/establishment/acts', ['practitioner']);

    expect(el.querySelector('hy-acts')).not.toBeNull();
  });

  it.each(['reception', 'secretary', 'practitioner', 'replacement'])('Given_%s_When_TheAgendaIsOpened_Then_TheScreenIsDisplayed', async (role) => {
    const { el } = await navigate('/agenda', [role]);

    expect(el.querySelector('hy-agenda')).not.toBeNull();
  });

  it.each(['secretary', 'practitioner'])('Given_%s_When_AvailabilityIsOpened_Then_TheScreenIsDisplayed', async (role) => {
    const { el } = await navigate('/agenda/availability', [role]);

    expect(el.querySelector('hy-availability')).not.toBeNull();
  });

  it.each(['reception', 'replacement'])('Given_%s_When_AvailabilityIsOpened_Then_RedirectedToMyEstablishment', async (role) => {
    const { harness } = await navigate('/agenda/availability', [role]);

    expect(harness.routeNativeElement?.querySelector('hy-availability')).toBeNull();
    expect(TestBed.inject(Router).url).toBe('/establishment');
  });

  it('Given_ARoleWithoutAgendaAccess_When_TheAgendaIsOpened_Then_RedirectedToMyEstablishment', async () => {
    await navigate('/agenda', ['billing']);

    expect(TestBed.inject(Router).url).toBe('/establishment');
  });

  it.each(['members', 'settings'])('Given_APractitionerWhoIsNotAdmin_When_%sIsOpened_Then_RedirectedToMyEstablishment', async (screen) => {
    const { el } = await navigate(`/establishment/${screen}`, ['practitioner']);

    expect(el.querySelector(`hy-${screen}`)).toBeNull();
    expect(TestBed.inject(Router).url).toBe('/establishment');
  });

  it.each(['members', 'acts', 'settings'])('Given_ASecretary_When_%sIsOpened_Then_RedirectedToMyEstablishment', async (screen) => {
    const { el, harness } = await navigate(`/establishment/${screen}`, ['secretary']);

    expect(el.querySelector(`hy-${screen}`)).toBeNull();
    expect(TestBed.inject(Router).url).toBe('/establishment');
    expect(el.querySelector('hy-establishment-member')).not.toBeNull();
    expect(harness).toBeTruthy();
  });
});
