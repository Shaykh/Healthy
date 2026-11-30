import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { GatewayHealthResponse, GatewayHealthService } from './gateway-health.service';

describe('GatewayHealthService', () => {
  let service: GatewayHealthService;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting()],
    });
    service = TestBed.inject(GatewayHealthService);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controller.verify());

  it('Given_GatewayUp_When_GetHealth_Then_GetsRelativeHealthAndReturnsBodyWithLatency', () => {
    const body: GatewayHealthResponse = {
      status: 'Healthy',
      totalDuration: 12,
      entries: { patient: { status: 'Healthy', description: 'ok', duration: 3 } },
    };
    let result: { body: GatewayHealthResponse; roundTripMs: number } | undefined;

    service.getHealth().subscribe((r) => (result = r));

    const req = controller.expectOne('/health');
    expect(req.request.method).toBe('GET');
    req.flush(body);
    expect(result!.body).toEqual(body);
    expect(Number.isInteger(result!.roundTripMs)).toBe(true);
    expect(result!.roundTripMs).toBeGreaterThanOrEqual(0);
  });

  it('Given_GatewayDown_When_GetHealth_Then_PropagatesError', () => {
    let status: number | undefined;

    service.getHealth().subscribe({ error: (e: { status: number }) => (status = e.status) });

    controller.expectOne('/health').flush('down', { status: 503, statusText: 'Service Unavailable' });
    expect(status).toBe(503);
  });
});
