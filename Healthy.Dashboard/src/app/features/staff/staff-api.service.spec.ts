import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { StaffResponse, StaffType, StaffWriteRequest } from './models/staff.models';
import type { PagedResult } from './models/staff.models';
import { StaffApiService } from './staff-api.service';

const BASE = '/api/v1/Staff';

const staff: StaffResponse = {
  id: '22222222-2222-2222-2222-222222222222',
  employeeNumber: 'S-2026-0001',
  firstName: 'John',
  lastName: 'Smith',
  fullName: 'John Smith',
  staffType: StaffType.Medical,
  role: 'doctor',
  department: 'Cardiology',
  specialties: ['Cardiology'],
  schedule: [{ dayOfWeek: 1, startTime: '08:00:00', endTime: '16:00:00' }],
  email: 'john@example.test',
  phoneNumber: null,
};

const writeRequest: StaffWriteRequest = {
  firstName: 'John',
  lastName: 'Smith',
  staffType: StaffType.Medical,
  role: 'doctor',
  specialties: ['Cardiology'],
  schedule: [],
};

describe('StaffApiService', () => {
  let service: StaffApiService;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting()],
    });
    service = TestBed.inject(StaffApiService);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controller.verify());

  it('Given_AllFilters_When_List_Then_GetsWithTrimmedFiltersAndPaging', () => {
    const paged: PagedResult<StaffResponse> = {
      items: [staff],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
      hasNextPage: false,
      hasPreviousPage: false,
    };
    let result: PagedResult<StaffResponse> | undefined;

    service
      .list({ page: 1, pageSize: 20, search: ' smith ', staffType: StaffType.NonMedical, role: ' nurse ' })
      .subscribe((r) => (result = r));

    const req = controller.expectOne((r) => r.url === BASE);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('20');
    expect(req.request.params.get('search')).toBe('smith');
    expect(req.request.params.get('staffType')).toBe('1');
    expect(req.request.params.get('role')).toBe('nurse');
    req.flush(paged);
    expect(result).toEqual(paged);
  });

  it('Given_StaffTypeZero_When_List_Then_StaffTypeParameterKept', () => {
    service.list({ page: 1, pageSize: 20, staffType: StaffType.Medical }).subscribe();

    const req = controller.expectOne((r) => r.url === BASE);
    expect(req.request.params.get('staffType')).toBe('0');
    req.flush({});
  });

  it('Given_NoOrBlankFilters_When_List_Then_OptionalParametersOmitted', () => {
    service.list({ page: 1, pageSize: 20, search: ' ', role: '  ' }).subscribe();

    const req = controller.expectOne((r) => r.url === BASE);
    expect(req.request.params.has('search')).toBe(false);
    expect(req.request.params.has('staffType')).toBe(false);
    expect(req.request.params.has('role')).toBe(false);
    req.flush({});
  });

  it('Given_Id_When_GetById_Then_GetsStaffResource', () => {
    let result: StaffResponse | undefined;

    service.getById(staff.id).subscribe((r) => (result = r));

    const req = controller.expectOne(`${BASE}/${staff.id}`);
    expect(req.request.method).toBe('GET');
    req.flush(staff);
    expect(result).toEqual(staff);
  });

  it('Given_Body_When_Create_Then_PostsBody', () => {
    service.create(writeRequest).subscribe();

    const req = controller.expectOne(BASE);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(writeRequest);
    req.flush(staff);
  });

  it('Given_IdAndBody_When_Update_Then_PutsBodyToStaffResource', () => {
    service.update(staff.id, writeRequest).subscribe();

    const req = controller.expectOne(`${BASE}/${staff.id}`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(writeRequest);
    req.flush(staff);
  });

  it('Given_Id_When_Delete_Then_DeletesStaffResource', () => {
    service.delete(staff.id).subscribe();

    const req = controller.expectOne(`${BASE}/${staff.id}`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });
  });
});
