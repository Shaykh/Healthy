import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatPaginator, PageEvent } from '@angular/material/paginator';
import { By } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { Observable, firstValueFrom, of, throwError } from 'rxjs';

import { NotificationMessage, NotificationService } from '../../../shared/ui/notification.service';
import { HTTP_ERROR_EN, provideTestTransloco } from '../../../testing/transloco-testing';
import { StaffType } from '../models/staff.models';
import type { PagedResult, StaffResponse, StaffWriteRequest } from '../models/staff.models';
import { StaffApiService } from '../staff-api.service';
import { StaffListComponent } from './staff-list.component';

const EN = {
  ...HTTP_ERROR_EN,
  staff: {
    title: 'Staff',
    searchPlaceholder: 'Search…',
    search: 'Search',
    searchAria: 'Search staff',
    filterStaffTypeAria: 'Filter by staff type',
    filterAllTypes: 'All types',
    roleFilterPlaceholder: 'Role…',
    roleFilterAria: 'Filter by role',
    newStaff: 'New staff member',
    dialogNew: 'New staff member',
    form: { create: 'Create', saveChanges: 'Save changes' },
    table: {
      employeeNumber: 'Employee #',
      name: 'Name',
      staffType: 'Type',
      typeMedical: 'Medical',
      typeNonMedical: 'Non-medical',
      role: 'Role',
      department: 'Department',
      email: 'Email',
      phone: 'Phone',
      actions: 'Actions',
      viewAria: 'View staff member',
      empty: 'No staff found.',
    },
    toast: { listErrorTitle: 'Staff', createSuccessTitle: 'Staff member created', createErrorTitle: 'Create failed' },
  },
  staffForm: {
    firstName: 'First name *',
    lastName: 'Last name *',
    staffType: 'Staff type',
    typeMedical: 'Medical',
    typeNonMedical: 'Non-medical',
    role: 'Role *',
    department: 'Department',
    specialtiesHint: 'Specialties',
    email: 'Email',
    phone: 'Phone',
    required: 'Required',
    invalidEmail: 'Invalid email',
    cancel: 'Cancel',
    scheduleLegend: 'Schedule',
    scheduleHint: 'Weekly slots',
    addSlot: 'Add slot',
    removeSlot: 'Remove slot',
    dayOfWeek: 'Day',
    startTime: 'Start',
    endTime: 'End',
    departmentRequiredMedical: 'Department is required for medical staff.',
  },
  ui: {
    paginator: {
      itemsPerPage: 'Rows per page',
      nextPage: 'Next page',
      previousPage: 'Previous page',
      firstPage: 'First page',
      lastPage: 'Last page',
      range: 'Showing {{start}} to {{end}} of {{length}}',
      rangeEmpty: 'No results',
    },
  },
};

const member = (id: string): StaffResponse => ({
  id,
  employeeNumber: `S-${id}`,
  firstName: 'John',
  lastName: 'Smith',
  fullName: 'John Smith',
  staffType: StaffType.Medical,
  role: 'doctor',
  department: 'Cardiology',
  specialties: [],
  schedule: [],
  email: null,
  phoneNumber: null,
});

const paged = (items: StaffResponse[], totalCount: number): PagedResult<StaffResponse> => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount,
  totalPages: Math.ceil(totalCount / 20),
  hasNextPage: false,
  hasPreviousPage: false,
});

interface ListOptions {
  search?: string;
  staffType?: number;
  role?: string;
  page: number;
  pageSize: number;
}

/** Faux service API (D2 : faux objet simple). */
class FakeStaffApi {
  readonly listCalls: ListOptions[] = [];
  readonly created: StaffWriteRequest[] = [];
  listResult: Observable<PagedResult<StaffResponse>> = of(paged([member('1'), member('2')], 45));
  createResult: Observable<StaffResponse> = of(member('9'));

  list(options: ListOptions): Observable<PagedResult<StaffResponse>> {
    this.listCalls.push(options);
    return this.listResult;
  }

  create(body: StaffWriteRequest): Observable<StaffResponse> {
    this.created.push(body);
    return this.createResult;
  }
}

class FakeNotifications {
  readonly added: NotificationMessage[] = [];
  add(message: NotificationMessage): void {
    this.added.push(message);
  }
}

class FakeRouter {
  readonly navigated: unknown[][] = [];
  navigate(commands: unknown[]): Promise<boolean> {
    this.navigated.push(commands);
    return Promise.resolve(true);
  }
}

const settle = (ms = 0): Promise<void> => new Promise((resolve) => setTimeout(resolve, ms));

describe('StaffListComponent', () => {
  let api: FakeStaffApi;
  let notifications: FakeNotifications;
  let router: FakeRouter;
  let fixture: ComponentFixture<StaffListComponent>;
  let component: StaffListComponent;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: StaffApiService, useValue: api },
        { provide: NotificationService, useValue: notifications },
        { provide: Router, useValue: router },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(StaffListComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await settle();
    fixture.detectChanges();
  };

  const pageEvent = (pageIndex: number, pageSize: number): PageEvent => ({
    pageIndex,
    pageSize,
    length: 45,
    previousPageIndex: 0,
  });

  const typed = (value: string): Event => ({ target: { value } }) as unknown as Event;

  beforeEach(() => {
    api = new FakeStaffApi();
    notifications = new FakeNotifications();
    router = new FakeRouter();
  });

  it('Given_NewComponent_When_Created_Then_LoadsFirstPageOfTwentyWithoutFilters', async () => {
    await create();

    expect(api.listCalls).toEqual([
      { search: undefined, staffType: undefined, role: undefined, page: 1, pageSize: 20 },
    ]);
    expect(component.rows().length).toBe(2);
    expect(component.totalCount()).toBe(45);
  });

  it('Given_ServerPaging_When_Rendered_Then_PaginatorUsesTotalCountAndSizes10_20_50', async () => {
    await create();

    const paginator = fixture.debugElement.query(By.directive(MatPaginator)).componentInstance as MatPaginator;
    expect(paginator.length).toBe(45);
    expect(paginator.pageSize).toBe(20);
    expect(paginator.pageSizeOptions).toEqual([10, 20, 50]);
  });

  it('Given_PageEvent_When_NextPage_Then_LoadsThatPageAndKeepsOffset', async () => {
    await create();

    component.onPage(pageEvent(2, 10));

    expect(api.listCalls[api.listCalls.length - 1].page).toBe(3);
    expect(api.listCalls[api.listCalls.length - 1].pageSize).toBe(10);
    expect(component.first()).toBe(20);
  });

  it('Given_Filters_When_SearchSubmitted_Then_FirstPageWithTrimmedSearchTypeAndRole', async () => {
    await create();
    component.onPage(pageEvent(2, 10));

    component.onSearchInput(typed('  smith '));
    component.onStaffTypeFilterChange(typed(String(StaffType.NonMedical)));
    component.onRoleInput(typed(' nurse  '));
    component.onSearchSubmit();

    expect(api.listCalls[api.listCalls.length - 1]).toEqual({
      search: 'smith',
      staffType: StaffType.NonMedical,
      role: 'nurse',
      page: 1,
      pageSize: 10,
    });
    expect(component.first()).toBe(0);
  });

  it('Given_ActiveSearchAndFilters_When_SearchFieldCleared_Then_ReloadsFirstPageKeepingAppliedFilters', async () => {
    await create();
    component.onSearchInput(typed('smith'));
    component.onStaffTypeFilterChange(typed(String(StaffType.NonMedical)));
    component.onRoleInput(typed('nurse'));
    component.onSearchSubmit();
    component.onPage(pageEvent(1, 10));
    component.onRoleInput(typed('doctor'));
    const callsBefore = api.listCalls.length;

    component.onSearchInput(typed(''));

    expect(api.listCalls.length).toBe(callsBefore + 1);
    expect(api.listCalls[api.listCalls.length - 1]).toEqual({
      search: undefined,
      staffType: StaffType.NonMedical,
      role: 'nurse',
      page: 1,
      pageSize: 10,
    });
    expect(component.first()).toBe(0);
  });

  it('Given_NoActiveSearch_When_SearchFieldCleared_Then_NoReload', async () => {
    await create();
    component.onSearchInput(typed('sm'));
    const callsBefore = api.listCalls.length;

    component.onSearchInput(typed(''));

    expect(api.listCalls.length).toBe(callsBefore);
  });

  it('Given_ActiveRoleAndFilters_When_RoleFieldCleared_Then_ReloadsFirstPageKeepingAppliedFilters', async () => {
    await create();
    component.onSearchInput(typed('smith'));
    component.onStaffTypeFilterChange(typed(String(StaffType.NonMedical)));
    component.onRoleInput(typed('nurse'));
    component.onSearchSubmit();
    component.onPage(pageEvent(1, 10));
    component.onSearchInput(typed('jones'));
    const callsBefore = api.listCalls.length;

    component.onRoleInput(typed(''));

    expect(api.listCalls.length).toBe(callsBefore + 1);
    expect(api.listCalls[api.listCalls.length - 1]).toEqual({
      search: 'smith',
      staffType: StaffType.NonMedical,
      role: undefined,
      page: 1,
      pageSize: 10,
    });
    expect(component.first()).toBe(0);
  });

  it('Given_NoActiveRole_When_RoleFieldCleared_Then_NoReload', async () => {
    await create();
    component.onRoleInput(typed('nu'));
    const callsBefore = api.listCalls.length;

    component.onRoleInput(typed(''));

    expect(api.listCalls.length).toBe(callsBefore);
  });

  it('Given_MedicalTypeZero_When_SearchSubmitted_Then_TypeZeroIsKept', async () => {
    await create();

    component.onStaffTypeFilterChange(typed(String(StaffType.Medical)));
    component.onSearchSubmit();

    expect(api.listCalls[api.listCalls.length - 1].staffType).toBe(0);
  });

  it('Given_AppliedFilters_When_StaffTypeSelected_Then_ReloadsFirstPageWithTypeKeepingAppliedFilters', async () => {
    await create();
    component.onSearchInput(typed('smith'));
    component.onRoleInput(typed('nurse'));
    component.onSearchSubmit();
    component.onPage(pageEvent(1, 10));
    component.onSearchInput(typed('jones'));
    const callsBefore = api.listCalls.length;

    component.onStaffTypeFilterChange(typed(String(StaffType.NonMedical)));

    expect(api.listCalls.length).toBe(callsBefore + 1);
    expect(api.listCalls[api.listCalls.length - 1]).toEqual({
      search: 'smith',
      staffType: StaffType.NonMedical,
      role: 'nurse',
      page: 1,
      pageSize: 10,
    });
    expect(component.first()).toBe(0);
  });

  it('Given_TypeFilterApplied_When_AllTypesSelected_Then_ReloadsWithoutTypeFilter', async () => {
    await create();
    component.onStaffTypeFilterChange(typed(String(StaffType.Medical)));
    const callsBefore = api.listCalls.length;

    component.onStaffTypeFilterChange(typed(''));

    expect(api.listCalls.length).toBe(callsBefore + 1);
    expect(api.listCalls[api.listCalls.length - 1].staffType).toBeUndefined();
  });

  it('Given_AllTypesSelected_When_SearchSubmitted_Then_NoTypeFilter', async () => {
    await create();

    component.onStaffTypeFilterChange(typed(''));
    component.onSearchSubmit();

    expect(api.listCalls[api.listCalls.length - 1].staffType).toBeUndefined();
  });

  it('Given_ListError_When_Loading_Then_ErrorNotificationAndEmptyRows', async () => {
    api.listResult = throwError(
      () => new HttpErrorResponse({ status: 503, error: { title: 'Service Unavailable', detail: 'Backend down.' } }),
    );

    await create();

    expect(component.rows()).toEqual([]);
    expect(notifications.added).toEqual([
      { severity: 'error', summary: 'Staff', detail: 'Server error. Backend down.', life: 8000 },
    ]);
  });

  const failThenRecover = async (): Promise<void> => {
    api.listResult = throwError(
      () => new HttpErrorResponse({ status: 503, error: { title: 'Service Unavailable', detail: 'Backend down.' } }),
    );
    await create();
    api.listResult = of(paged([member('7')], 1));
  };

  it('Given_ListError_When_SearchSubmittedAfterRecovery_Then_ListReloads', async () => {
    await failThenRecover();

    component.onSearchInput(typed('smith'));
    component.onSearchSubmit();

    expect(api.listCalls.length).toBe(2);
    expect(component.rows().length).toBe(1);
    expect(component.totalCount()).toBe(1);
  });

  it('Given_ListError_When_NextPageAfterRecovery_Then_PageLoads', async () => {
    await failThenRecover();

    component.onPage(pageEvent(1, 20));

    expect(api.listCalls.length).toBe(2);
    expect(api.listCalls[1].page).toBe(2);
    expect(component.rows().length).toBe(1);
  });

  it('Given_ListError_When_CreateSucceedsAfterRecovery_Then_TableReloads', async () => {
    await failThenRecover();

    component.onCreateSave({ firstName: 'J', lastName: 'S', staffType: StaffType.Medical, role: 'doctor' } as StaffWriteRequest);

    expect(api.listCalls.length).toBe(2);
    expect(component.rows().length).toBe(1);
  });

  it('Given_NoRows_When_NotLoading_Then_ShowsTranslatedEmptyMessage', async () => {
    api.listResult = of(paged([], 0));

    await create();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No staff found.');
  });

  it('Given_Rows_When_Rendered_Then_TypeLabelsAreTranslated', async () => {
    await create();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Medical');
    expect(text).toContain('Cardiology');
  });

  it('Given_Member_When_View_Then_NavigatesToDetail', async () => {
    await create();

    component.viewStaff('abc');

    expect(router.navigated).toEqual([['/staff', 'abc']]);
  });

  it('Given_ValidBody_When_CreateSucceeds_Then_SuccessNotificationAndSamePageReloaded', async () => {
    await create();
    component.onPage(pageEvent(1, 10));
    const body = { firstName: 'John', lastName: 'Smith' } as StaffWriteRequest;

    component.onCreateSave(body);

    expect(api.created).toEqual([body]);
    expect(notifications.added).toEqual([
      { severity: 'success', summary: 'Staff member created', detail: 'John Smith' },
    ]);
    expect(api.listCalls[api.listCalls.length - 1].page).toBe(2);
    expect(api.listCalls[api.listCalls.length - 1].pageSize).toBe(10);
  });

  it('Given_CreateError_When_Saving_Then_ErrorNotificationAndNoReload', async () => {
    await create();
    const callsBefore = api.listCalls.length;
    api.createResult = throwError(
      () => new HttpErrorResponse({ status: 400, error: { title: 'Bad Request', detail: 'Role is invalid.' } }),
    );

    component.onCreateSave({ firstName: 'J' } as StaffWriteRequest);

    expect(notifications.added).toEqual([
      { severity: 'error', summary: 'Create failed', detail: 'The submitted data is invalid. Role is invalid.', life: 8000 },
    ]);
    expect(api.listCalls.length).toBe(callsBefore);
  });

  it('Given_NewStaffButton_When_Clicked_Then_OpensDialogWithTranslatedTitleAndForm', async () => {
    await create();

    component.openCreate();
    await settle(50);

    const dialog = TestBed.inject(MatDialog);
    expect(dialog.openDialogs.length).toBe(1);
    const container = document.querySelector('mat-dialog-container');
    expect(container?.querySelector('h2')?.textContent).toContain('New staff member');
    expect(container?.querySelector('app-staff-form')).not.toBeNull();
    dialog.closeAll();
  });

  it('Given_OpenDialog_When_CreateCancelled_Then_DialogCloses', async () => {
    await create();
    component.openCreate();
    await settle(50);

    component.onCreateCancelled();
    await settle(500);

    expect(TestBed.inject(MatDialog).openDialogs.length).toBe(0);
  });
});
