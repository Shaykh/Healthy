import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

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
      providers: [provideRouter(routes), provideTestTransloco({ en: EN })],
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
