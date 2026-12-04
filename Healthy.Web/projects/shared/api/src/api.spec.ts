import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { GATEWAY_CONFIG, GatewayConfig } from '@healthy/shared/http';

import { Api, ApiConfiguration, provideHealthyApi, searchDirectory } from '../index';

describe('generated API client', () => {
  const gateway: GatewayConfig = { gatewayUrl: 'http://gateway.test/' };
  let http: HttpTestingController;
  let api: Api;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        { provide: GATEWAY_CONFIG, useValue: gateway },
        provideHealthyApi(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(Api);
  });

  afterEach(() => http.verify());

  it('Given the gateway URL, When the configuration is resolved, Then the root URL is the gateway without trailing slash', () => {
    expect(TestBed.inject(ApiConfiguration).rootUrl).toBe('http://gateway.test');
  });

  it('Given search filters, When searchDirectory is invoked, Then it sends a GET with the query parameters to the gateway', async () => {
    const result = api.invoke(searchDirectory, { q: 'dupont', specialty: 'cardiologie', page: 2, pageSize: 10, acceptsCmu: true });

    const request = http.expectOne((r) => r.url === 'http://gateway.test/api/v1/directory/search');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('q')).toBe('dupont');
    expect(request.request.params.get('specialty')).toBe('cardiologie');
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('10');
    expect(request.request.params.get('acceptsCmu')).toBe('true');
    expect(request.request.params.has('commune')).toBe(false);

    request.flush({ items: [] });
    await expect(result).resolves.toEqual({ items: [] });
  });

  it('Given no filter, When searchDirectory is invoked, Then no query parameter is sent', () => {
    const result = api.invoke(searchDirectory);

    const request = http.expectOne('http://gateway.test/api/v1/directory/search');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual([]);
    request.flush({ items: [] });
    return result;
  });
});
