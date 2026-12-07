import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AuthService } from '@healthy/shared/auth';
import {
  authBearerInterceptor,
  correlationIdInterceptor,
  GATEWAY_CONFIG,
  gatewayBaseUrlInterceptor,
} from '@healthy/shared/http';

import { TranslocoHttpLoader } from './transloco-http.loader';

describe('TranslocoHttpLoader', () => {
  it('Given_Language_When_GetTranslation_Then_GetsAppFileAndSharedFileOfThatLanguage', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const loader = TestBed.inject(TranslocoHttpLoader);
    const controller = TestBed.inject(HttpTestingController);
    let result: unknown;

    loader.getTranslation('fr').subscribe((t) => (result = t));

    const req = controller.expectOne('/i18n/fr.json');
    expect(req.request.method).toBe('GET');
    controller.expectOne('/i18n/shared/fr.json').flush({});
    req.flush({ shell: { signIn: 'Se connecter' } });
    expect(result).toEqual({ shell: { signIn: 'Se connecter' } });
    controller.verify();
  });

  it('Given_FileRequestFails_When_GetTranslation_Then_EmitsEmptyTranslationWithoutError', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const loader = TestBed.inject(TranslocoHttpLoader);
    const controller = TestBed.inject(HttpTestingController);
    let result: unknown;
    let failed = false;

    loader.getTranslation('fr').subscribe({ next: (t) => (result = t), error: () => (failed = true) });

    controller.expectOne('/i18n/fr.json').flush('boom', { status: 500, statusText: 'Server Error' });
    controller.expectOne('/i18n/shared/fr.json').flush('boom', { status: 500, statusText: 'Server Error' });
    expect(failed).toBe(false);
    expect(result).toEqual({});
    controller.verify();
  });

  it('Given_GatewayUrlAndInterceptors_When_GetTranslation_Then_FileRequestedOnAppOriginWithoutApiHeaders', () => {
    {
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(
            withInterceptors([gatewayBaseUrlInterceptor, correlationIdInterceptor, authBearerInterceptor]),
          ),
          provideHttpClientTesting(),
          { provide: GATEWAY_CONFIG, useValue: { gatewayUrl: 'http://gw.test:5160' } },
          { provide: AuthService, useValue: { getAccessToken: () => 'secret-token' } },
        ],
      });
      const loader = TestBed.inject(TranslocoHttpLoader);
      const controller = TestBed.inject(HttpTestingController);

      loader.getTranslation('fr').subscribe();

      for (const url of ['/i18n/fr.json', '/i18n/shared/fr.json']) {
        const req = controller.expectOne(url);
        expect(req.request.headers.has('Authorization')).toBe(false);
        expect(req.request.headers.has('X-Correlation-ID')).toBe(false);
        req.flush({});
      }
      controller.verify();
    }
  });

  it('Given_SharedAndAppFiles_When_GetTranslation_Then_DeepMergedWithAppKeysWinning', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const loader = TestBed.inject(TranslocoHttpLoader);
    const controller = TestBed.inject(HttpTestingController);
    let result: unknown;

    loader.getTranslation('en').subscribe((t) => (result = t));

    controller.expectOne('/i18n/shared/en.json').flush({ errors: { common: { internal: 'Shared internal', other: 'Shared other' } }, ui: { ok: 'OK' } });
    controller.expectOne('/i18n/en.json').flush({ errors: { common: { internal: 'App internal' } }, shell: { title: 'App' } });

    expect(result).toEqual({
      errors: { common: { internal: 'App internal', other: 'Shared other' } },
      ui: { ok: 'OK' },
      shell: { title: 'App' },
    });
    controller.verify();
  });

  it('Given_OnlySharedFileFails_When_GetTranslation_Then_AppKeysStillLoaded', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const loader = TestBed.inject(TranslocoHttpLoader);
    const controller = TestBed.inject(HttpTestingController);
    let result: unknown;

    loader.getTranslation('en').subscribe((t) => (result = t));

    controller.expectOne('/i18n/shared/en.json').flush('boom', { status: 404, statusText: 'Not Found' });
    controller.expectOne('/i18n/en.json').flush({ shell: { title: 'App' } });

    expect(result).toEqual({ shell: { title: 'App' } });
    controller.verify();
  });
});
