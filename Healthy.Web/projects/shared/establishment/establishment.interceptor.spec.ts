import { HttpClient, provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { GATEWAY_CONFIG, GatewayConfig, gatewayBaseUrlInterceptor } from '@healthy/shared/http';

import { ActiveEstablishmentService } from './active-establishment.service';
import { establishmentInterceptor } from './establishment.interceptor';

describe('establishmentInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let establishment: ActiveEstablishmentService;
  const gateway: GatewayConfig = { gatewayUrl: 'http://gateway.test:5160' };

  beforeEach(() => {
    sessionStorage.clear();
    gateway.gatewayUrl = 'http://gateway.test:5160';
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withXhr(), withInterceptors([gatewayBaseUrlInterceptor, establishmentInterceptor])),
        provideHttpClientTesting(),
        { provide: GATEWAY_CONFIG, useValue: gateway },
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
    establishment = TestBed.inject(ActiveEstablishmentService);
  });

  afterEach(() => {
    controller.verify();
    sessionStorage.clear();
  });

  it('Given_ActiveEstablishmentAndGatewayRequest_When_Sent_Then_HeaderAdded', () => {
    establishment.set('est-1');

    http.get('/api/v1/Patients').subscribe();

    const req = controller.expectOne('http://gateway.test:5160/api/v1/Patients');
    expect(req.request.headers.get('X-Establishment-Id')).toBe('est-1');
    req.flush({});
  });

  it('Given_NoActiveEstablishment_When_Sent_Then_NoHeader', () => {
    http.get('/api/v1/Patients').subscribe();

    const req = controller.expectOne('http://gateway.test:5160/api/v1/Patients');
    expect(req.request.headers.has('X-Establishment-Id')).toBe(false);
    req.flush({});
  });

  it('Given_ActiveEstablishmentAndOtherOrigin_When_Sent_Then_NoHeader', () => {
    establishment.set('est-1');

    http.get('https://other.test/resource').subscribe();

    const req = controller.expectOne('https://other.test/resource');
    expect(req.request.headers.has('X-Establishment-Id')).toBe(false);
    req.flush({});
  });

  it('Given_UrlSharingGatewayPrefixButOtherHost_When_Sent_Then_NoHeader', () => {
    establishment.set('est-1');

    http.get('http://gateway.test:5160.evil.test/x').subscribe();

    const req = controller.expectOne('http://gateway.test:5160.evil.test/x');
    expect(req.request.headers.has('X-Establishment-Id')).toBe(false);
    req.flush({});
  });

  it('Given_EmptyGatewayUrlAndRelativeUrl_When_Sent_Then_HeaderAdded', () => {
    gateway.gatewayUrl = '';
    establishment.set('est-1');

    http.get('/api/v1/Patients').subscribe();

    const req = controller.expectOne('/api/v1/Patients');
    expect(req.request.headers.get('X-Establishment-Id')).toBe('est-1');
    req.flush({});
  });

  it('Given_EmptyGatewayUrlAndAbsoluteUrl_When_Sent_Then_NoHeader', () => {
    gateway.gatewayUrl = '';
    establishment.set('est-1');

    http.get('https://other.test/x').subscribe();

    const req = controller.expectOne('https://other.test/x');
    expect(req.request.headers.has('X-Establishment-Id')).toBe(false);
    req.flush({});
  });
});
