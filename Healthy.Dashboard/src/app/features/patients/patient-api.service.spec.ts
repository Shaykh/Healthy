import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import type { PagedResult, PatientResponse, PatientWriteRequest } from './models/patient.models';
import { PatientApiService } from './patient-api.service';

const BASE = '/api/v1/Patients';

const patient: PatientResponse = {
  id: '11111111-1111-1111-1111-111111111111',
  patientNumber: 'P-2026-0001',
  firstName: 'Jane',
  lastName: 'Doe',
  fullName: 'Jane Doe',
  dateOfBirth: '1990-04-12',
  email: 'jane@example.test',
  phoneNumber: null,
  lastActivityDate: '2026-11-27T08:00:00Z',
};

const writeRequest: PatientWriteRequest = {
  firstName: 'Jane',
  lastName: 'Doe',
  dateOfBirth: '1990-04-12',
  email: 'jane@example.test',
};

describe('PatientApiService', () => {
  let service: PatientApiService;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting()],
    });
    service = TestBed.inject(PatientApiService);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controller.verify());

  it('Given_PageAndSearch_When_List_Then_GetsWithTrimmedSearchAndPaging', () => {
    const paged: PagedResult<PatientResponse> = {
      items: [patient],
      page: 2,
      pageSize: 10,
      totalCount: 11,
      totalPages: 2,
      hasNextPage: false,
      hasPreviousPage: true,
    };
    let result: PagedResult<PatientResponse> | undefined;

    service.list({ page: 2, pageSize: 10, search: '  doe ' }).subscribe((r) => (result = r));

    const req = controller.expectOne((r) => r.url === BASE);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('page')).toBe('2');
    expect(req.request.params.get('pageSize')).toBe('10');
    expect(req.request.params.get('search')).toBe('doe');
    req.flush(paged);
    expect(result).toEqual(paged);
  });

  it('Given_BlankSearch_When_List_Then_SearchParameterOmitted', () => {
    service.list({ page: 1, pageSize: 20, search: '   ' }).subscribe();

    const req = controller.expectOne((r) => r.url === BASE);
    expect(req.request.params.has('search')).toBe(false);
    req.flush({});
  });

  it('Given_Id_When_GetById_Then_GetsPatientResource', () => {
    let result: PatientResponse | undefined;

    service.getById(patient.id).subscribe((r) => (result = r));

    const req = controller.expectOne(`${BASE}/${patient.id}`);
    expect(req.request.method).toBe('GET');
    req.flush(patient);
    expect(result).toEqual(patient);
  });

  it('Given_Body_When_Create_Then_PostsBody', () => {
    service.create(writeRequest).subscribe();

    const req = controller.expectOne(BASE);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(writeRequest);
    req.flush(patient);
  });

  it('Given_IdAndBody_When_Update_Then_PutsBodyToPatientResource', () => {
    service.update(patient.id, writeRequest).subscribe();

    const req = controller.expectOne(`${BASE}/${patient.id}`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(writeRequest);
    req.flush(patient);
  });

  it('Given_Id_When_Delete_Then_DeletesPatientResource', () => {
    service.delete(patient.id).subscribe();

    const req = controller.expectOne(`${BASE}/${patient.id}`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });
  });
});
