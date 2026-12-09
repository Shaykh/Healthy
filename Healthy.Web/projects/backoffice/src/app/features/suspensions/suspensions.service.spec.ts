import { TestBed } from '@angular/core/testing';

import {
  Api,
  getEstablishmentForVerification,
  getProfessionalForVerification,
  suspendEstablishment,
  suspendProfessional,
} from '@healthy/shared/api';
import { VerificationsService } from '../verifications/verifications.service';
import { SuspensionsService } from './suspensions.service';

class FakeApi {
  readonly calls: { fn: unknown; params: unknown }[] = [];
  readonly responses = new Map<unknown, unknown>();
  failWith: unknown = null;
  invoke(fn: unknown, params: unknown): Promise<unknown> {
    this.calls.push({ fn, params });
    return this.failWith ? Promise.reject(this.failWith) : Promise.resolve(this.responses.get(fn));
  }
}

const ID = '3f2b8c1e-0b1a-4c5d-9e6f-1a2b3c4d5e6f';

describe('SuspensionsService', () => {
  let api: FakeApi;
  let pending: { subjectId: string; subjectKind: string; displayName: string }[];
  let verified: [string, string][];
  let service: SuspensionsService;

  beforeEach(() => {
    api = new FakeApi();
    verified = [];
    pending = [
      { subjectId: 'p1', subjectKind: 'professional', displayName: 'Awa Traoré' },
      { subjectId: 'e1', subjectKind: 'establishment', displayName: 'Clinique Awa' },
    ];
    TestBed.configureTestingModule({
      providers: [
        { provide: Api, useValue: api },
        {
          provide: VerificationsService,
          useValue: {
            listPending: () => Promise.resolve(pending),
            verify: (kind: string, id: string) => {
              verified.push([kind, id]);
              return Promise.resolve();
            },
          },
        },
      ],
    });
    service = TestBed.inject(SuspensionsService);
  });

  it('Given_ProfessionalId_When_Find_Then_LoadsTheFileAndReturnsItsStatus', async () => {
    api.responses.set(getProfessionalForVerification, {
      id: ID,
      firstName: 'Awa',
      lastName: 'Traoré',
      verificationStatus: 'suspended',
    });

    const targets = await service.find('professional', ID);

    expect(targets).toEqual([{ kind: 'professional', id: ID, name: 'Awa Traoré', status: 'suspended' }]);
  });

  it('Given_EstablishmentId_When_Find_Then_LoadsTheFile', async () => {
    api.responses.set(getEstablishmentForVerification, {
      establishment: { id: ID, name: 'Clinique', status: 'published' },
      documents: [],
      sites: [],
    });

    const targets = await service.find('establishment', ID);

    expect(targets).toEqual([{ kind: 'establishment', id: ID, name: 'Clinique', status: 'published' }]);
  });

  it('Given_UnknownId_When_Find_Then_NoResult', async () => {
    api.failWith = { status: 404 };

    expect(await service.find('professional', ID)).toEqual([]);
  });

  it('Given_ServerError_When_Find_Then_ErrorPropagates', async () => {
    api.failWith = { status: 500 };

    await expect(service.find('professional', ID)).rejects.toEqual({ status: 500 });
  });

  it('Given_Name_When_Find_Then_FiltersTheQueueByKindAndName', async () => {
    const targets = await service.find('professional', ' awa ');

    expect(targets).toEqual([{ kind: 'professional', id: 'p1', name: 'Awa Traoré', status: 'pending' }]);
  });

  it('Given_EmptyQuery_When_Find_Then_NoCall', async () => {
    expect(await service.find('professional', '  ')).toEqual([]);
    expect(api.calls).toEqual([]);
  });

  it('Given_Kinds_When_Suspend_Then_SendsTheInput', async () => {
    const input = { reason: 'Fraude', until: '2027-01-01', cancelUpcomingAppointments: true };

    await service.suspend('professional', 'p1', input);
    await service.suspend('establishment', 'e1', input);

    expect(api.calls).toEqual([
      { fn: suspendProfessional, params: { professionalId: 'p1', body: input } },
      { fn: suspendEstablishment, params: { establishmentId: 'e1', body: input } },
    ]);
  });

  it('Given_Kinds_When_Lift_Then_VerifiesTheSubject', async () => {
    await service.lift('professional', 'p1');
    await service.lift('establishment', 'e1');

    expect(verified).toEqual([
      ['professional', 'p1'],
      ['establishment', 'e1'],
    ]);
  });
});
