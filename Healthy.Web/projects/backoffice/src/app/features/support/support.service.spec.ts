import { TestBed } from '@angular/core/testing';

import { Api, supportSearchProfessionals } from '@healthy/shared/api';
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
});
