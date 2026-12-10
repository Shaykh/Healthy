import { HttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { Api, getMyProfessionalProfile } from '@healthy/shared/api';
import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, ESTABLISHMENT_HEADER } from '@healthy/shared/establishment';
import { GATEWAY_CONFIG } from '@healthy/shared/http';

import { appConfig } from './app.config';

describe('appConfig (pro-portal)', () => {
  let controller: HttpTestingController;
  let http: HttpClient;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      // Le backend de test remplace le XHR de l'application, les intercepteurs de appConfig restent en place.
      providers: [...appConfig.providers, provideHttpClientTesting()],
    });
    controller = TestBed.inject(HttpTestingController);
    http = TestBed.inject(HttpClient);
  });

  afterEach(() => {
    controller.verify();
    sessionStorage.clear();
  });

  it('Given_AnActiveEstablishment_When_AGatewayCallIsMade_Then_TheEstablishmentInterceptorAddsTheHeader', () => {
    TestBed.inject(ActiveEstablishmentService).set('est-1');
    const gatewayUrl = TestBed.inject(GATEWAY_CONFIG).gatewayUrl;

    http.get('/api/v1/directory/search').subscribe();

    const request = controller.expectOne(`${gatewayUrl}/api/v1/directory/search`);
    expect(request.request.headers.get(ESTABLISHMENT_HEADER)).toBe('est-1');
    request.flush({});
  });

  it('Given_NoActiveEstablishment_When_AGatewayCallIsMade_Then_NoEstablishmentHeaderIsSent', () => {
    http.get('/api/v1/directory/search').subscribe();

    const gatewayUrl = TestBed.inject(GATEWAY_CONFIG).gatewayUrl;
    const request = controller.expectOne(`${gatewayUrl}/api/v1/directory/search`);
    expect(request.request.headers.has(ESTABLISHMENT_HEADER)).toBe(false);
    request.flush({});
  });

  it('Given_TheApplication_When_Started_Then_TheKeycloakClientOfThisApplicationIsConfigured', () => {
    const config = TestBed.inject(AUTH_CONFIG);

    expect(config.realm).toBe('professionals');
    expect(config.clientId).toBe('healthy-pro-web');
  });

  it('Given_ASession_When_AGatewayCallIsMade_Then_TheBearerTokenIsSent', () => {
    vi.spyOn(TestBed.inject(AuthService), 'getAccessToken').mockReturnValue('jwt-1');

    http.get('/api/v1/directory/search').subscribe();

    const gatewayUrl = TestBed.inject(GATEWAY_CONFIG).gatewayUrl;
    const request = controller.expectOne(`${gatewayUrl}/api/v1/directory/search`);
    expect(request.request.headers.get('Authorization')).toBe('Bearer jwt-1');
    request.flush({});
  });

  it('Given_TheGeneratedApiClient_When_ACallIsMade_Then_ItTargetsTheGatewayWithTheBearerToken', async () => {
    vi.spyOn(TestBed.inject(AuthService), 'getAccessToken').mockReturnValue('jwt-1');
    const gatewayUrl = TestBed.inject(GATEWAY_CONFIG).gatewayUrl;

    const call = TestBed.inject(Api).invoke(getMyProfessionalProfile);

    const request = controller.expectOne(`${gatewayUrl}/api/v1/professionals/me`);
    expect(request.request.headers.get('Authorization')).toBe('Bearer jwt-1');
    request.flush({ id: 'p-1' });
    await expect(call).resolves.toMatchObject({ id: 'p-1' });
  });

  it('Given_AGatewayCall_When_Sent_Then_TheCorrelationIdInterceptorIsRegistered', () => {
    http.get('/api/v1/directory/search').subscribe();

    const gatewayUrl = TestBed.inject(GATEWAY_CONFIG).gatewayUrl;
    const request = controller.expectOne(`${gatewayUrl}/api/v1/directory/search`);
    expect(request.request.headers.has('X-Correlation-ID')).toBe(true);
    request.flush({});
  });
});
