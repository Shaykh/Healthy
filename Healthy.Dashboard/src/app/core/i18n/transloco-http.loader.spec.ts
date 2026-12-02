import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AuthService } from '../auth/auth.service';
import { overrideEnvironment } from '../../testing/environment-override';
import { authBearerInterceptor, correlationIdInterceptor, gatewayBaseUrlInterceptor } from '../http/http-interceptors';
import { TranslocoHttpLoader } from './transloco-http.loader';

describe('TranslocoHttpLoader', () => {
  it('Given_Language_When_GetTranslation_Then_GetsJsonFileOfThatLanguage', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const loader = TestBed.inject(TranslocoHttpLoader);
    const controller = TestBed.inject(HttpTestingController);
    let result: unknown;

    loader.getTranslation('fr').subscribe((t) => (result = t));

    const req = controller.expectOne('/i18n/fr.json');
    expect(req.request.method).toBe('GET');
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
    expect(failed).toBe(false);
    expect(result).toEqual({});
    controller.verify();
  });

  it('Given_GatewayUrlAndInterceptors_When_GetTranslation_Then_FileRequestedOnAppOriginWithoutApiHeaders', () => {
    const restoreEnvironment = overrideEnvironment({ gatewayUrl: 'http://gw.test:5160' });
    try {
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(
            withInterceptors([gatewayBaseUrlInterceptor, correlationIdInterceptor, authBearerInterceptor]),
          ),
          provideHttpClientTesting(),
          { provide: AuthService, useValue: { getAccessToken: () => 'secret-token' } },
        ],
      });
      const loader = TestBed.inject(TranslocoHttpLoader);
      const controller = TestBed.inject(HttpTestingController);

      loader.getTranslation('fr').subscribe();

      const req = controller.expectOne('/i18n/fr.json');
      expect(req.request.headers.has('Authorization')).toBe(false);
      expect(req.request.headers.has('X-Correlation-ID')).toBe(false);
      req.flush({});
      controller.verify();
    } finally {
      restoreEnvironment();
    }
  });
});
