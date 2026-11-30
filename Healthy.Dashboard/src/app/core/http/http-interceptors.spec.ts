import { HttpClient, HttpInterceptorFn, provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { overrideEnvironment } from '../../testing/environment-override';
import { AuthService } from '../auth/auth.service';
import { CorrelationIdService } from './correlation-id.service';
import {
  authBearerInterceptor,
  correlationIdInterceptor,
  gatewayBaseUrlInterceptor,
} from './http-interceptors';

/** Faux AuthService : seul `getAccessToken` est utilisé par l'intercepteur. */
class FakeAuthService {
  token: string | null = null;
  getAccessToken(): string | null {
    return this.token;
  }
}

describe('http interceptors', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let restoreEnvironment: (() => void) | undefined;

  const setup = (interceptor: HttpInterceptorFn, auth?: FakeAuthService): void => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withXhr(), withInterceptors([interceptor])),
        provideHttpClientTesting(),
        ...(auth ? [{ provide: AuthService, useValue: auth }] : []),
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
  };

  afterEach(() => {
    controller.verify();
    restoreEnvironment?.();
    restoreEnvironment = undefined;
  });

  describe('gatewayBaseUrlInterceptor', () => {
    beforeEach(() => {
      restoreEnvironment = overrideEnvironment({ gatewayUrl: 'http://gateway.test:5160/' });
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
      restoreEnvironment?.();
      restoreEnvironment = overrideEnvironment({ gatewayUrl: '' });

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

    it('Given_Token_When_Request_Then_AddsBearerHeader', () => {
      auth.token = 'abc.def.ghi';

      http.get('/x').subscribe();

      const req = controller.expectOne('/x');
      expect(req.request.headers.get('Authorization')).toBe('Bearer abc.def.ghi');
      req.flush({});
    });

    it('Given_NoToken_When_Request_Then_NoAuthorizationHeader', () => {
      http.get('/x').subscribe();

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
