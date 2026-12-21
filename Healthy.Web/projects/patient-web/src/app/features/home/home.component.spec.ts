import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AuthService } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { PatientSession } from '../../core/patient-session';
import { HomeComponent } from './home.component';

const EN = {
  home: {
    title: 'Welcome',
    lead: 'Lead',
    soon: 'Soon',
    pendingTitle: 'Account created',
    pendingText: 'Complete your profile to continue.',
    continue: 'Finish my registration',
  },
};

describe('HomeComponent (patient-web, D17)', () => {
  interface State {
    authenticated: boolean;
    loaded?: boolean;
    complete?: boolean;
    error?: string | null;
  }

  const render = async (state: State): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        { provide: AuthService, useValue: { authenticated: signal(state.authenticated) } },
        {
          provide: PatientSession,
          useValue: { loaded: signal(state.loaded ?? true), complete: signal(state.complete ?? false), loadError: signal(state.error ?? null) },
        },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const fixture = TestBed.createComponent(HomeComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_NoSession_When_Rendered_Then_NoRegistrationReminderIsDisplayed', async () => {
    const el = await render({ authenticated: false });

    expect(el.querySelector('h1.home__title')?.textContent).toContain('Welcome');
    expect(el.querySelector('section.home__pending')).toBeNull();
  });

  it('Given_AnyVisitor_When_Rendered_Then_TheHomeOffersTheSearchAndTheCoverageWithoutAccount', async () => {
    const el = await render({ authenticated: false });

    expect(el.querySelector('a.home__find')?.getAttribute('href')).toBe('/search');
    expect(el.querySelector('a.home__coverage')?.getAttribute('href')).toBe('/coverage');
  });

  it('Given_AnIncompleteRegistration_When_Rendered_Then_TheReminderLinksToTheRegistration', async () => {
    const el = await render({ authenticated: true });

    const pending = el.querySelector('section.home__pending');
    expect(pending?.querySelector('h2')?.textContent).toContain('Account created');
    expect(pending?.textContent).toContain('Complete your profile to continue.');
    expect(pending?.querySelector('a.home__continue')?.getAttribute('href')).toBe('/onboarding/profile');
  });

  it('Given_ACompleteRegistration_When_Rendered_Then_NoReminder', async () => {
    expect((await render({ authenticated: true, complete: true })).querySelector('section.home__pending')).toBeNull();
  });

  it('Given_TheAccountIsNotLoadedYetOrFailedToLoad_When_Rendered_Then_NoReminder', async () => {
    expect((await render({ authenticated: true, loaded: false })).querySelector('section.home__pending')).toBeNull();
  });

  it('Given_ALoadError_When_Rendered_Then_NoReminder', async () => {
    expect((await render({ authenticated: true, error: 'boom' })).querySelector('section.home__pending')).toBeNull();
  });
});
