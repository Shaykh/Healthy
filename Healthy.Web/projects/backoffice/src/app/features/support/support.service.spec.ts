import { TestBed } from '@angular/core/testing';

import { Api, supportGetEstablishments, supportSearchProfessionals } from '@healthy/shared/api';
import { SupportService } from './support.service';

class FakeApi {
  readonly calls: { fn: unknown; params: unknown }[] = [];
  invoke(fn: unknown, params: unknown): Promise<unknown> {
    this.calls.push({ fn, params });
    return Promise.resolve([{ id: 'p1' }]);
  }
}

describe('SupportService', () => {
  it('Given_Email_When_Search_Then_CallsSupportSearchWithTheTrimmedEmail', async () => {
    const api = new FakeApi();
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });

    const accounts = await TestBed.inject(SupportService).searchProfessionals('  awa@example.org ');

    expect(accounts).toEqual([{ id: 'p1' }] as never);
    expect(api.calls).toEqual([{ fn: supportSearchProfessionals, params: { email: 'awa@example.org' } }]);
  });

  // RCT-12-21 (S4) : noms des établissements des appartenances.
  it('Given_SeveralEstablishmentIds_When_GetEstablishments_Then_OneCallWithTheDistinctIdentifiers', async () => {
    const api = new FakeApi();
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });

    const found = await TestBed.inject(SupportService).getEstablishments(['e1', 'e2', 'e1']);

    expect(found).toEqual([{ id: 'p1' }] as never);
    expect(api.calls).toEqual([{ fn: supportGetEstablishments, params: { ids: ['e1', 'e2'] } }]);
  });

  it('Given_NoEstablishmentId_When_GetEstablishments_Then_NoCall', async () => {
    const api = new FakeApi();
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });

    expect(await TestBed.inject(SupportService).getEstablishments([])).toEqual([]);
    expect(api.calls).toEqual([]);
  });
});
