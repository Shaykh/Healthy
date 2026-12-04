import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';

import { TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';

import { appConfig } from './app.config';

/** Langue initiale de l'application (patient-web) : français par défaut, langue mémorisée prioritaire (décision du 04/12/2026). */
describe('appConfig language (patient-web)', () => {
  const start = (): TranslocoService => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers] });
    return TestBed.inject(TranslocoService);
  };

  beforeEach(() => {
    localStorage.removeItem(TRANSLATION_STORAGE_LANG_KEY);
    document.documentElement.lang = '';
  });

  afterEach(() => {
    localStorage.removeItem(TRANSLATION_STORAGE_LANG_KEY);
    document.documentElement.lang = 'en';
  });

  it('Given_NoStoredLanguage_When_ApplicationStarts_Then_ActiveLanguageIsFrench', () => {
    const transloco = start();

    expect(transloco.getActiveLang()).toBe('fr');
    expect(document.documentElement.lang).toBe('fr');
  });

  it('Given_StoredEnglish_When_ApplicationStarts_Then_StoredLanguageIsKept', () => {
    localStorage.setItem(TRANSLATION_STORAGE_LANG_KEY, 'en');

    const transloco = start();

    expect(transloco.getActiveLang()).toBe('en');
    expect(document.documentElement.lang).toBe('en');
  });
});
