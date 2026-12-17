import { TestBed } from '@angular/core/testing';

import { Api, adminImportCoverageCatalog, listCoverageCatalogVersions } from '@healthy/shared/api';
import { CoverageCatalogService } from './coverage-catalog.service';

class FakeApi {
  readonly calls: { fn: unknown; params: unknown }[] = [];
  invoke(fn: unknown, params: unknown): Promise<unknown> {
    this.calls.push({ fn, params });
    return Promise.resolve(fn === listCoverageCatalogVersions ? [{ id: 'v1' }] : { source: 's' });
  }
}

describe('CoverageCatalogService', () => {
  let api: FakeApi;
  let service: CoverageCatalogService;

  beforeEach(() => {
    api = new FakeApi();
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    service = TestBed.inject(CoverageCatalogService);
  });

  it('Given_Service_When_ListingVersions_Then_CallsTheHistoryOperation', async () => {
    expect(await service.listVersions()).toEqual([{ id: 'v1' }]);
    expect(api.calls[0].fn).toBe(listCoverageCatalogVersions);
  });

  it('Given_Catalog_When_Importing_Then_SendsItWithAUuidIdempotencyKey', async () => {
    const body = { source: 's', referenceDate: '2026-12-01', coveredServices: [], conventionedEstablishmentIds: [] };

    await service.import(body);

    expect(api.calls[0].fn).toBe(adminImportCoverageCatalog);
    const params = api.calls[0].params as { body: unknown; 'Idempotency-Key': string };
    expect(params.body).toBe(body);
    expect(params['Idempotency-Key']).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/);
  });
});
