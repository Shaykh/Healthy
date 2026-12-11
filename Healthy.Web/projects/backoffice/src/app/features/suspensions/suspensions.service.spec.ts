import { TestBed } from '@angular/core/testing';

import {
  adminSearchEstablishments,
  adminSearchProfessionals,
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
  let listPendingCalls: number;
  let verified: [string, string][];
  let service: SuspensionsService;

  beforeEach(() => {
    api = new FakeApi();
    verified = [];
    listPendingCalls = 0;
    TestBed.configureTestingModule({
      providers: [
        { provide: Api, useValue: api },
        {
          provide: VerificationsService,
          useValue: {
            listPending: () => {
              listPendingCalls++;
              return Promise.resolve([]);
            },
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

  // RCT-12-20 : la recherche par nom interroge les routes de recherche de l'administrateur (tout statut), plus la file des vérifications.
  it('Given_ProfessionalName_When_Find_Then_CallsTheAdminSearchWithTheTrimmedTextAndKeepsTheRealStatusAndEmail', async () => {
    api.responses.set(adminSearchProfessionals, [
      { id: 'p1', firstName: 'Awa', lastName: 'Traoré', email: 'awa@example.org', profession: 'medecin', verificationStatus: 'verified' },
      { id: 'p2', firstName: 'Awa', lastName: 'Koné', email: 'awa.kone@example.org', profession: 'infirmier', verificationStatus: 'suspended' },
    ]);

    const targets = await service.find('professional', ' awa ');

    expect(api.calls).toEqual([{ fn: adminSearchProfessionals, params: { q: 'awa' } }]);
    expect(targets).toEqual([
      { kind: 'professional', id: 'p1', name: 'Awa Traoré', email: 'awa@example.org', status: 'verified' },
      { kind: 'professional', id: 'p2', name: 'Awa Koné', email: 'awa.kone@example.org', status: 'suspended' },
    ]);
    expect(listPendingCalls).toBe(0);
  });

  it('Given_EstablishmentName_When_Find_Then_CallsTheAdminSearchAndKeepsThePublishedStatus', async () => {
    api.responses.set(adminSearchEstablishments, [{ id: 'e1', name: 'Clinique Awa', kind: 'clinic', status: 'published' }]);

    const targets = await service.find('establishment', 'Clinique');

    expect(api.calls).toEqual([{ fn: adminSearchEstablishments, params: { q: 'Clinique' } }]);
    expect(targets).toEqual([{ kind: 'establishment', id: 'e1', name: 'Clinique Awa', status: 'published' }]);
    expect(listPendingCalls).toBe(0);
  });

  it('Given_Email_When_Find_Then_TheTextIsSentAsIs', async () => {
    api.responses.set(adminSearchProfessionals, []);

    expect(await service.find('professional', 'awa@example')).toEqual([]);
    expect(api.calls).toEqual([{ fn: adminSearchProfessionals, params: { q: 'awa@example' } }]);
  });

  it('Given_OneCharacter_When_Find_Then_NoCallIsMade', async () => {
    expect(await service.find('professional', ' a ')).toEqual([]);
    expect(await service.find('establishment', 'a')).toEqual([]);
    expect(api.calls).toEqual([]);
  });

  it('Given_ServerErrorOnNameSearch_When_Find_Then_ErrorPropagates', async () => {
    api.failWith = { status: 400 };

    await expect(service.find('establishment', 'Clinique')).rejects.toEqual({ status: 400 });
  });

  it('Given_AProfessionalWithoutNames_When_Find_Then_TheEmailStandsInForTheName', async () => {
    api.responses.set(adminSearchProfessionals, [{ id: 'p3', firstName: '', lastName: '', email: 'shell@example.org', profession: '', verificationStatus: 'draft' }]);

    const targets = await service.find('professional', 'shell');

    expect(targets).toEqual([{ kind: 'professional', id: 'p3', name: 'shell@example.org', email: 'shell@example.org', status: 'draft' }]);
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
