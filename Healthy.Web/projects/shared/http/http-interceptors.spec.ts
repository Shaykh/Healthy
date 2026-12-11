import { HttpClient, HttpInterceptorFn, provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AuthService } from '@healthy/shared/auth';
import { CorrelationIdService } from './correlation-id.service';
import { GATEWAY_CONFIG, GatewayConfig } from './gateway-config';
import {
  authBearerInterceptor,
  correlationIdInterceptor,
  gatewayBaseUrlInterceptor,
} from './http-interceptors';

/**
 * Faux AuthService : l'intercepteur demande un jeton valable (`getValidAccessToken`, renouvelé au besoin) ; `getAccessToken`
 * rend le jeton en mémoire, éventuellement expiré, que l'intercepteur ne doit pas envoyer tel quel.
 */
class FakeAuthService {
  token: string | null = null;
  /** Jeton rendu après renouvellement ; par défaut, le jeton en mémoire. */
  validToken: string | null | undefined;
  getAccessToken(): string | null {
    return this.token;
  }
  getValidAccessToken(): Promise<string | null> {
    return Promise.resolve(this.validToken === undefined ? this.token : this.validToken);
  }
}

/** Laisse s'exécuter les promesses en attente (renouvellement du jeton) avant d'inspecter les requêtes émises. */
const flushPromises = (): Promise<void> => new Promise((resolve) => setTimeout(resolve, 0));

describe('http interceptors', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  const gateway: GatewayConfig = { gatewayUrl: '' };

  const setup = (interceptor: HttpInterceptorFn, auth?: FakeAuthService): void => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withXhr(), withInterceptors([interceptor])),
        provideHttpClientTesting(),
        { provide: GATEWAY_CONFIG, useValue: gateway },
        ...(auth ? [{ provide: AuthService, useValue: auth }] : []),
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
  };

  afterEach(() => {
    controller.verify();
    gateway.gatewayUrl = '';
  });

  describe('gatewayBaseUrlInterceptor', () => {
    beforeEach(() => {
      gateway.gatewayUrl = 'http://gateway.test:5160/';
      setup(gatewayBaseUrlInterceptor);
    });

    it('Given_RelativeUrlWithLeadingSlash_When_Request_Then_PrefixedByGatewayUrl', () => {
      http.get('/api/v1/Patients').subscribe();

      const req = controller.expectOne('http://gateway.test:5160/api/v1/Patients');
      expect(req.request.url).toBe('http://gateway.test:5160/api/v1/Patients');
      req.flush({});
    });

    it('Given_RelativeUrlWithoutLeadingSlash_When_Request_Then_SlashAddedAndPrefixed', () => {
      http.get('api/v1/Staff').subscribe();

      const req = controller.expectOne('http://gateway.test:5160/api/v1/Staff');
      expect(req.request.url).toBe('http://gateway.test:5160/api/v1/Staff');
      req.flush({});
    });

    it('Given_AbsoluteUrl_When_Request_Then_Unchanged', () => {
      http.get('https://other.test/resource').subscribe();

      const req = controller.expectOne('https://other.test/resource');
      expect(req.request.url).toBe('https://other.test/resource');
      req.flush({});
    });

    it('Given_RelativePathStartingWithHttp_When_Request_Then_PrefixedByGatewayUrl', () => {
      // AN-07-02 : `httpfoo/bar` est un chemin relatif, pas une URL absolue.
      http.get('httpfoo/bar').subscribe();

      const req = controller.expectOne('http://gateway.test:5160/httpfoo/bar');
      expect(req.request.url).toBe('http://gateway.test:5160/httpfoo/bar');
      req.flush({});
    });

    it('Given_AbsoluteUrlInUpperCase_When_Request_Then_Unchanged', () => {
      http.get('HTTPS://other.test/resource').subscribe();

      const req = controller.expectOne('HTTPS://other.test/resource');
      expect(req.request.url).toBe('HTTPS://other.test/resource');
      req.flush({});
    });

    it('Given_EmptyGatewayUrl_When_Request_Then_RelativeUrlUnchanged', () => {
      gateway.gatewayUrl = '';

      http.get('/health').subscribe();

      const req = controller.expectOne('/health');
      expect(req.request.url).toBe('/health');
      req.flush({});
    });
  });

  describe('authBearerInterceptor', () => {
    let auth: FakeAuthService;

    beforeEach(() => {
      auth = new FakeAuthService();
      setup(authBearerInterceptor, auth);
    });

    it('Given_Token_When_Request_Then_AddsBearerHeader', async () => {
      auth.token = 'abc.def.ghi';

      http.get('/x').subscribe();
      await flushPromises();

      const req = controller.expectOne('/x');
      expect(req.request.headers.get('Authorization')).toBe('Bearer abc.def.ghi');
      req.flush({});
    });

    it('Given_ExpiredTokenRenewedBeforeRequest_When_Request_Then_SendsRenewedToken', async () => {
      // Recette it. 12 : au-delà de la durée du jeton d'accès (5 min), le jeton expiré était envoyé et la Gateway répondait 401.
      auth.token = 'expired.token';
      auth.validToken = 'renewed.token';

      http.get('/x').subscribe();
      await flushPromises();

      const req = controller.expectOne('/x');
      expect(req.request.headers.get('Authorization')).toBe('Bearer renewed.token');
      req.flush({});
    });

    it('Given_NoToken_When_Request_Then_NoAuthorizationHeader', async () => {
      http.get('/x').subscribe();
      await flushPromises();

      const req = controller.expectOne('/x');
      expect(req.request.headers.has('Authorization')).toBe(false);
      req.flush({});
    });
  });

  describe('correlationIdInterceptor', () => {
    beforeEach(() => setup(correlationIdInterceptor));

    it('Given_Request_When_Sent_Then_AddsCorrelationIdHeaderFromService', () => {
      const expected = TestBed.inject(CorrelationIdService).getId();

      http.get('/x').subscribe();

      const req = controller.expectOne('/x');
      expect(req.request.headers.get('X-Correlation-ID')).toBe(expected);
      req.flush({});
    });

    it('Given_TwoRequests_When_Sent_Then_SameCorrelationId', () => {
      http.get('/a').subscribe();
      http.get('/b').subscribe();

      const first = controller.expectOne('/a');
      const second = controller.expectOne('/b');
      expect(first.request.headers.get('X-Correlation-ID')).toBe(
        second.request.headers.get('X-Correlation-ID'),
      );
      first.flush({});
      second.flush({});
    });
  });
});
