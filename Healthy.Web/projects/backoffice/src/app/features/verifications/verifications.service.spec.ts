import { TestBed } from '@angular/core/testing';

import {
  Api,
  getEstablishmentForVerification,
  getProfessionalForVerification,
  getVerificationDocument,
  listPendingEstablishmentVerifications,
  listPendingProfessionalVerifications,
  rejectEstablishment,
  rejectProfessional,
  verifyEstablishment,
  verifyProfessional,
} from '@healthy/shared/api';
import { VerificationsService } from './verifications.service';

interface Call {
  fn: unknown;
  params: unknown;
}

/** Faux client d'API : enregistre les appels et rend la réponse enregistrée pour la fonction. */
class FakeApi {
  readonly calls: Call[] = [];
  readonly responses = new Map<unknown, unknown>();
  invoke(fn: unknown, params: unknown): Promise<unknown> {
    this.calls.push({ fn, params });
    return Promise.resolve(this.responses.get(fn));
  }
}

describe('VerificationsService', () => {
  let api: FakeApi;
  let service: VerificationsService;

  beforeEach(() => {
    api = new FakeApi();
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    service = TestBed.inject(VerificationsService);
  });

  it('Given_TwoQueues_When_ListPending_Then_MergedAndSortedBySubmissionDate', async () => {
    api.responses.set(listPendingProfessionalVerifications, {
      items: [
        { subjectId: 'p1', subjectKind: 'professional', displayName: 'Awa', submittedAt: '2026-12-03T10:00:00Z' },
        { subjectId: 'p2', subjectKind: 'professional', displayName: 'Koffi', submittedAt: '2026-12-01T10:00:00Z' },
      ],
    });
    api.responses.set(listPendingEstablishmentVerifications, {
      items: [
        { subjectId: 'e1', subjectKind: 'establishment', displayName: 'Clinique', submittedAt: '2026-12-02T10:00:00Z' },
      ],
    });

    const entries = await service.listPending();

    expect(entries.map((e) => e.subjectId)).toEqual(['p2', 'e1', 'p1']);
  });

  it('Given_NoSubmissionDate_When_ListPending_Then_EntryGoesLast', async () => {
    api.responses.set(listPendingProfessionalVerifications, {
      items: [
        { subjectId: 'p1', subjectKind: 'professional', displayName: 'A' },
        { subjectId: 'p2', subjectKind: 'professional', displayName: 'B', submittedAt: '2026-12-01T10:00:00Z' },
      ],
    });
    api.responses.set(listPendingEstablishmentVerifications, { items: [] });

    const entries = await service.listPending();

    expect(entries.map((e) => e.subjectId)).toEqual(['p2', 'p1']);
  });

  it('Given_Kinds_When_GetFile_Then_CallsTheMatchingOperation', async () => {
    api.responses.set(getProfessionalForVerification, { id: 'p1' });
    api.responses.set(getEstablishmentForVerification, { establishment: { id: 'e1' }, documents: [], sites: [] });

    await service.getProfessionalFile('p1');
    await service.getEstablishmentFile('e1');

    expect(api.calls).toEqual([
      { fn: getProfessionalForVerification, params: { professionalId: 'p1' } },
      { fn: getEstablishmentForVerification, params: { establishmentId: 'e1' } },
    ]);
  });

  it('Given_Document_When_DocumentLink_Then_ReturnsTheSignedLink', async () => {
    api.responses.set(getVerificationDocument, { url: 'https://store/doc', expiresAt: 'x' });

    const link = await service.documentLink('d1');

    expect(link.url).toBe('https://store/doc');
    expect(api.calls[0]).toEqual({ fn: getVerificationDocument, params: { documentId: 'd1' } });
  });

  it('Given_Kinds_When_Verify_Then_CallsTheMatchingOperation', async () => {
    await service.verify('professional', 'p1');
    await service.verify('establishment', 'e1');

    expect(api.calls).toEqual([
      { fn: verifyProfessional, params: { professionalId: 'p1' } },
      { fn: verifyEstablishment, params: { establishmentId: 'e1' } },
    ]);
  });

  it('Given_Kinds_When_Reject_Then_SendsTheTrimmedReason', async () => {
    await service.reject('professional', 'p1', '  Pièce illisible ');
    await service.reject('establishment', 'e1', 'Autorisation absente');

    expect(api.calls).toEqual([
      { fn: rejectProfessional, params: { professionalId: 'p1', body: { reason: 'Pièce illisible' } } },
      { fn: rejectEstablishment, params: { establishmentId: 'e1', body: { reason: 'Autorisation absente' } } },
    ]);
  });
});
