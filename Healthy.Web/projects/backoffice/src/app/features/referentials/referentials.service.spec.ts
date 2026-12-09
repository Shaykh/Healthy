import { TestBed } from '@angular/core/testing';

import { Api, listReferentials, upsertReferential } from '@healthy/shared/api';
import { ReferentialsService } from './referentials.service';

class FakeApi {
  readonly calls: { fn: unknown; params: unknown }[] = [];
  invoke(fn: unknown, params: unknown): Promise<unknown> {
    this.calls.push({ fn, params });
    return Promise.resolve(fn === listReferentials ? [{ code: 'a', label: 'A' }] : undefined);
  }
}

describe('ReferentialsService', () => {
  let api: FakeApi;
  let service: ReferentialsService;

  beforeEach(() => {
    api = new FakeApi();
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    service = TestBed.inject(ReferentialsService);
  });

  it('Given_Kind_When_List_Then_IncludesInactiveEntries', async () => {
    const items = await service.list('professions');

    expect(items).toEqual([{ code: 'a', label: 'A' }]);
    expect(api.calls[0]).toEqual({ fn: listReferentials, params: { kind: 'professions', includeInactive: true } });
  });

  it('Given_Item_When_Upsert_Then_PutsItByKindAndCode', async () => {
    const item = { code: 'doctor', label: 'Médecin', active: true, requiresOrderRegistration: true };

    await service.upsert('professions', item);

    expect(api.calls[0]).toEqual({ fn: upsertReferential, params: { kind: 'professions', code: 'doctor', body: item } });
  });
});
