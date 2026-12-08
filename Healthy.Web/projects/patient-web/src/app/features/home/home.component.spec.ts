import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AuthService } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { HomeComponent } from './home.component';

const EN = {
  home: {
    title: 'Welcome',
    lead: 'Lead',
    soon: 'Soon',
    pendingTitle: 'Account created',
    pendingText: 'Complete your profile to continue.',
  },
};

describe('HomeComponent (patient-web, D17)', () => {
  const render = async (authenticated: boolean): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [provideTestTransloco({ en: EN }), { provide: AuthService, useValue: { authenticated: signal(authenticated) } }],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const fixture = TestBed.createComponent(HomeComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_NoSession_When_Rendered_Then_NoProfileReminderIsDisplayed', async () => {
    const el = await render(false);

    expect(el.querySelector('h1.home__title')?.textContent).toContain('Welcome');
    expect(el.querySelector('section.home__pending')).toBeNull();
  });

  it('Given_ASession_When_Rendered_Then_AccountCreatedProfileToCompleteIsDisplayed', async () => {
    const el = await render(true);

    const pending = el.querySelector('section.home__pending');
    expect(pending?.querySelector('h2')?.textContent).toContain('Account created');
    expect(pending?.textContent).toContain('Complete your profile to continue.');
  });
});
