import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot, Router, UrlTree } from '@angular/router';
import { provideRouter } from '@angular/router';

import { onboardingGuard, OnboardingStep, registrationGuard } from './registration.guard';
import { PatientSession } from './patient-session';

describe('registration guards (D4, D11)', () => {
  let state: { registered: boolean; consents: boolean; error: string | null };
  let router: Router;

  beforeEach(() => {
    state = { registered: true, consents: true, error: null };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: PatientSession,
          useValue: {
            ensureLoaded: () => Promise.resolve(),
            registered: () => state.registered,
            consentsEverGranted: () => state.consents,
            loadError: () => state.error,
          },
        },
      ],
    });
    router = TestBed.inject(Router);
  });

  const run = (guard: typeof registrationGuard): Promise<boolean | UrlTree> =>
    TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot)) as Promise<boolean | UrlTree>;
  const url = (result: boolean | UrlTree): string => router.serializeUrl(result as UrlTree);

  it('Given_NoProfile_When_OpeningAProtectedScreen_Then_RedirectedToTheProfileStep', async () => {
    state.registered = false;
    state.consents = false;

    expect(url(await run(registrationGuard))).toBe('/onboarding/profile');
  });

  it('Given_ProfileWithoutConsents_When_OpeningAProtectedScreen_Then_RedirectedToTheConsentsStep', async () => {
    state.consents = false;

    expect(url(await run(registrationGuard))).toBe('/onboarding/consents');
  });

  it('Given_CompleteRegistration_When_OpeningAProtectedScreen_Then_Allowed', async () => {
    expect(await run(registrationGuard)).toBe(true);
  });

  it('Given_ABookingAddress_When_RegistrationIsMissing_Then_TheChoiceIsKeptForTheEndOfRegistration', async () => {
    state.consents = false;

    await TestBed.runInInjectionContext(() => registrationGuard({} as ActivatedRouteSnapshot, { url: '/rendez-vous/reserver?slotId=s' } as RouterStateSnapshot));

    expect(sessionStorage.getItem('hy.patient.returnUrl')).toBe('/rendez-vous/reserver?slotId=s');
  });

  it('Given_AnotherScreen_When_RegistrationIsMissing_Then_NothingIsKept', async () => {
    sessionStorage.clear();
    state.consents = false;

    await TestBed.runInInjectionContext(() => registrationGuard({} as ActivatedRouteSnapshot, { url: '/profile' } as RouterStateSnapshot));

    expect(sessionStorage.getItem('hy.patient.returnUrl')).toBeNull();
  });

  it('Given_ALoadError_When_OpeningAProtectedScreen_Then_AllowedSoTheScreenShowsTheError', async () => {
    state.registered = false;
    state.error = 'boom';

    expect(await run(registrationGuard)).toBe(true);
  });

  const onboarding = (step: OnboardingStep): typeof registrationGuard => onboardingGuard(step);

  it('Given_NoProfile_When_OpeningTheProfileStep_Then_Allowed', async () => {
    state.registered = false;

    expect(await run(onboarding('profile'))).toBe(true);
  });

  it('Given_NoProfile_When_OpeningTheConsentsStep_Then_RedirectedToTheProfileStep', async () => {
    state.registered = false;

    expect(url(await run(onboarding('consents')))).toBe('/onboarding/profile');
  });

  it('Given_ConsentsWithdrawnAfterRegistration_When_OpeningProtectedScreensAndSteps_Then_NotRedirected', async () => {
    // Historique présent (jamais accordés = faux seulement à l'inscription) : `consentsEverGranted` reste vrai même si `consentsComplete` est faux.
    state.consents = true;

    expect(await run(registrationGuard)).toBe(true);
    expect(url(await run(onboarding('consents')))).toBe('/');
  });

  it('Given_ProfileWithoutConsents_When_OpeningTheProfileStep_Then_RedirectedToTheConsentsStep', async () => {
    state.consents = false;

    expect(url(await run(onboarding('profile')))).toBe('/onboarding/consents');
  });

  it('Given_CompleteRegistration_When_OpeningAStep_Then_RedirectedHome', async () => {
    expect(url(await run(onboarding('consents')))).toBe('/');
  });

  it('Given_ALoadError_When_OpeningAStep_Then_Allowed', async () => {
    state.error = 'boom';

    expect(await run(onboarding('consents'))).toBe(true);
  });
});
