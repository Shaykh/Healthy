import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AUTH_CONFIG } from '@healthy/shared/auth';
import { provideTestTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { ShellComponent } from './shell.component';

const EN = {
  lang: { en: 'English', fr: 'Français' },
  shell: { logoAlt: 'Seneya, back to home', language: 'Language', footer: '© {{year}} Seneya. All rights reserved.' },
};
const FR = {
  lang: { en: 'English', fr: 'Français' },
  shell: { logoAlt: "Seneya, retour à l'accueil", language: 'Langue', footer: '© {{year}} Seneya. Tous droits réservés.' },
};

describe('ShellComponent', () => {
  let fixture: ComponentFixture<ShellComponent>;
  let transloco: TranslocoService;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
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
    expect(el.querySelector('header app-establishment-selector')).not.toBeNull();
    expect(el.querySelector('main hy-route-breadcrumb')).not.toBeNull();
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
});
