import { TestBed } from '@angular/core/testing';

import {
  Api,
  supportChangePatientPhone,
  supportGetAccount,
  supportGetEstablishments,
  supportListPatientAppointments,
  supportSearchAccounts,
  supportSearchProfessionals,
} from '@healthy/shared/api';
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

describe('SupportService (comptes patients)', () => {
  it('Given_Phone_When_SearchPatients_Then_CallsSupportSearchAccountsWithTheTrimmedPhoneAndReturnsItems', async () => {
    const calls: { fn: unknown; params: unknown }[] = [];
    const api = {
      invoke: (fn: unknown, params: unknown) => {
        calls.push({ fn, params });
        return Promise.resolve({ items: [{ id: 'a1' }], page: 1, pageSize: 20, totalCount: 1 });
      },
    };
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });

    const items = await TestBed.inject(SupportService).searchPatients(' +2250700000001 ');

    expect(items).toEqual([{ id: 'a1' }] as never);
    expect(calls).toEqual([{ fn: supportSearchAccounts, params: { phone: '+2250700000001' } }]);
  });

  it('Given_PatientId_When_GetPatientAccount_Then_CallsSupportGetAccount', async () => {
    const calls: { fn: unknown; params: unknown }[] = [];
    const api = {
      invoke: (fn: unknown, params: unknown) => {
        calls.push({ fn, params });
        return Promise.resolve({ id: 'a1' });
      },
    };
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });

    await TestBed.inject(SupportService).getPatientAccount('a1');

    expect(calls).toEqual([{ fn: supportGetAccount, params: { patientId: 'a1' } }]);
  });

  it('Given_PatientId_When_GetPatientAppointments_Then_CallsSupportListPatientAppointments', async () => {
    const api = new FakeApi();
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });

    await TestBed.inject(SupportService).getPatientAppointments('a1', 2);

    expect(api.calls).toEqual([{ fn: supportListPatientAppointments, params: { patientId: 'a1', page: 2, pageSize: 20 } }]);
  });

  it('Given_NewPhoneAndIdentityCheck_When_ChangePatientPhone_Then_PostsTheBody', async () => {
    const calls: { fn: unknown; params: unknown }[] = [];
    const api = {
      invoke: (fn: unknown, params: unknown) => {
        calls.push({ fn, params });
        return Promise.resolve({});
      },
    };
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });

    await TestBed.inject(SupportService).changePatientPhone('a1', ' +2250700000002 ', ' pièce vérifiée ');

    expect(calls).toEqual([
      { fn: supportChangePatientPhone, params: { patientId: 'a1', body: { newPhone: '+2250700000002', identityCheck: 'pièce vérifiée' } } },
    ]);
  });
});
