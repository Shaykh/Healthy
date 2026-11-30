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
import type { PagedResult, PatientResponse, PatientWriteRequest } from '../models/patient.models';
import { PatientApiService } from '../patient-api.service';
import { PatientListComponent } from './patient-list.component';

const EN = {
  ...HTTP_ERROR_EN,
  patients: {
    title: 'Patients',
    searchPlaceholder: 'Search…',
    search: 'Search',
    searchAria: 'Search patients',
    newPatient: 'New patient',
    dialogNew: 'New patient',
    form: { create: 'Create', saveChanges: 'Save changes' },
    table: {
      patientNumber: 'Patient #',
      name: 'Name',
      dateOfBirth: 'Date of birth',
      email: 'Email',
      phone: 'Phone',
      lastActivity: 'Last activity',
      actions: 'Actions',
      viewAria: 'View patient',
      empty: 'No patients found.',
    },
    toast: { listErrorTitle: 'Patients', createSuccessTitle: 'Patient created', createErrorTitle: 'Create failed' },
  },
  patientForm: {
    firstName: 'First name *',
    lastName: 'Last name *',
    dateOfBirth: 'Date of birth *',
    email: 'Email',
    phone: 'Phone',
    required: 'Required',
    invalidEmail: 'Invalid email',
    cancel: 'Cancel',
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

const patient = (id: string): PatientResponse => ({
  id,
  patientNumber: `P-${id}`,
  firstName: 'Jane',
  lastName: 'Doe',
  fullName: 'Jane Doe',
  dateOfBirth: '1990-04-12',
  email: null,
  phoneNumber: null,
  lastActivityDate: '2026-11-27T08:00:00Z',
});

const paged = (items: PatientResponse[], totalCount: number): PagedResult<PatientResponse> => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount,
  totalPages: Math.ceil(totalCount / 20),
  hasNextPage: false,
  hasPreviousPage: false,
});

/** Faux service API : enregistre les appels de liste et de création (D2 : faux objet simple). */
class FakePatientApi {
  readonly listCalls: { search?: string; page: number; pageSize: number }[] = [];
  readonly created: PatientWriteRequest[] = [];
  listResult: Observable<PagedResult<PatientResponse>> = of(paged([patient('1'), patient('2')], 45));
  createResult: Observable<PatientResponse> = of(patient('9'));

  list(options: { search?: string; page: number; pageSize: number }): Observable<PagedResult<PatientResponse>> {
    this.listCalls.push(options);
    return this.listResult;
  }

  create(body: PatientWriteRequest): Observable<PatientResponse> {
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

/** Laisse les abonnements et les animations de dialogue se terminer. */
const settle = (ms = 0): Promise<void> => new Promise((resolve) => setTimeout(resolve, ms));

describe('PatientListComponent', () => {
  let api: FakePatientApi;
  let notifications: FakeNotifications;
  let router: FakeRouter;
  let fixture: ComponentFixture<PatientListComponent>;
  let component: PatientListComponent;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: PatientApiService, useValue: api },
        { provide: NotificationService, useValue: notifications },
        { provide: Router, useValue: router },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(PatientListComponent);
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

  beforeEach(() => {
    api = new FakePatientApi();
    notifications = new FakeNotifications();
    router = new FakeRouter();
  });

  it('Given_NewComponent_When_Created_Then_LoadsFirstPageOfTwentyWithoutSearch', async () => {
    await create();

    expect(api.listCalls).toEqual([{ search: undefined, page: 1, pageSize: 20 }]);
    expect(component.rows().length).toBe(2);
    expect(component.totalCount()).toBe(45);
  });

  it('Given_ServerPaging_When_Rendered_Then_PaginatorUsesTotalCountAndSizes10_20_50', async () => {
    await create();

    const paginator = fixture.debugElement.query(By.directive(MatPaginator)).componentInstance as MatPaginator;
    expect(paginator.length).toBe(45);
    expect(paginator.pageSize).toBe(20);
    expect(paginator.pageIndex).toBe(0);
    expect(paginator.pageSizeOptions).toEqual([10, 20, 50]);
  });

  it('Given_PageEvent_When_NextPage_Then_LoadsThatPageAndKeepsOffset', async () => {
    await create();

    component.onPage(pageEvent(2, 10));

    expect(api.listCalls[api.listCalls.length - 1]).toEqual({ search: undefined, page: 3, pageSize: 10 });
    expect(component.first()).toBe(20);
    expect(component.pageSize()).toBe(10);
  });

  it('Given_PageSizeChange_When_FiftyRows_Then_LoadsWithNewSize', async () => {
    await create();

    component.onPage(pageEvent(0, 50));

    expect(api.listCalls[api.listCalls.length - 1]).toEqual({ search: undefined, page: 1, pageSize: 50 });
    expect(component.pageSize()).toBe(50);
  });

  it('Given_PageThree_When_SearchSubmitted_Then_FirstPageWithTrimmedSearch', async () => {
    await create();
    component.onPage(pageEvent(2, 10));

    component.onSearchInput({ target: { value: '  doe ' } } as unknown as Event);
    component.onSearchSubmit();

    expect(api.listCalls[api.listCalls.length - 1]).toEqual({ search: 'doe', page: 1, pageSize: 10 });
    expect(component.first()).toBe(0);
  });

  it('Given_ActiveSearch_When_FieldCleared_Then_ReloadsFirstPageWithoutSearch', async () => {
    await create();
    component.onSearchInput({ target: { value: 'doe' } } as unknown as Event);
    component.onSearchSubmit();
    component.onPage(pageEvent(1, 10));
    const callsBefore = api.listCalls.length;

    component.onSearchInput({ target: { value: '' } } as unknown as Event);

    expect(api.listCalls.length).toBe(callsBefore + 1);
    expect(api.listCalls[api.listCalls.length - 1]).toEqual({ search: undefined, page: 1, pageSize: 10 });
    expect(component.searchQuery()).toBe('');
    expect(component.first()).toBe(0);
  });

  it('Given_NoActiveSearch_When_FieldCleared_Then_NoReload', async () => {
    await create();
    component.onSearchInput({ target: { value: 'do' } } as unknown as Event);
    const callsBefore = api.listCalls.length;

    component.onSearchInput({ target: { value: '' } } as unknown as Event);

    expect(api.listCalls.length).toBe(callsBefore);
  });

  it('Given_BlankSearch_When_Submitted_Then_NoSearchParameter', async () => {
    await create();

    component.onSearchInput({ target: { value: '   ' } } as unknown as Event);
    component.onSearchSubmit();

    expect(api.listCalls[api.listCalls.length - 1].search).toBeUndefined();
  });

  it('Given_ListError_When_Loading_Then_ErrorNotificationAndEmptyRows', async () => {
    api.listResult = throwError(
      () => new HttpErrorResponse({ status: 503, error: { title: 'Service Unavailable', detail: 'Backend down.' } }),
    );

    await create();

    expect(component.rows()).toEqual([]);
    expect(component.totalCount()).toBe(0);
    expect(notifications.added).toEqual([
      { severity: 'error', summary: 'Patients', detail: 'Server error. Backend down.', life: 8000 },
    ]);
  });

  const failThenRecover = async (): Promise<void> => {
    api.listResult = throwError(
      () => new HttpErrorResponse({ status: 503, error: { title: 'Service Unavailable', detail: 'Backend down.' } }),
    );
    await create();
    api.listResult = of(paged([patient('7')], 1));
  };

  it('Given_ListError_When_SearchSubmittedAfterRecovery_Then_ListReloads', async () => {
    await failThenRecover();

    component.onSearchInput({ target: { value: 'doe' } } as unknown as Event);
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

    component.onCreateSave({ firstName: 'J', lastName: 'D', dateOfBirth: '1990-04-12' });

    expect(api.listCalls.length).toBe(2);
    expect(component.rows().length).toBe(1);
  });

  it('Given_NoRows_When_NotLoading_Then_ShowsTranslatedEmptyMessage', async () => {
    api.listResult = of(paged([], 0));

    await create();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No patients found.');
  });

  it('Given_Rows_When_Rendered_Then_OneRowPerPatientWithViewButtonLabelled', async () => {
    await create();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelectorAll('tr.mat-mdc-row').length).toBe(2);
    expect(el.querySelector('button[aria-label="View patient"]')).not.toBeNull();
  });

  it('Given_Patient_When_View_Then_NavigatesToDetail', async () => {
    await create();

    component.viewPatient('abc');

    expect(router.navigated).toEqual([['/patients', 'abc']]);
  });

  it('Given_ValidBody_When_CreateSucceeds_Then_SuccessNotificationAndSamePageReloaded', async () => {
    await create();
    component.onPage(pageEvent(1, 10));
    const body: PatientWriteRequest = { firstName: 'Jane', lastName: 'Doe', dateOfBirth: '1990-04-12' };

    component.onCreateSave(body);

    expect(api.created).toEqual([body]);
    expect(notifications.added).toEqual([
      { severity: 'success', summary: 'Patient created', detail: 'Jane Doe' },
    ]);
    expect(api.listCalls[api.listCalls.length - 1]).toEqual({ search: undefined, page: 2, pageSize: 10 });
    expect(component.createSaving()).toBe(false);
  });

  it('Given_CreateError_When_Saving_Then_ErrorNotificationAndNoReload', async () => {
    await create();
    const callsBefore = api.listCalls.length;
    api.createResult = throwError(
      () => new HttpErrorResponse({ status: 400, error: { title: 'Bad Request', detail: 'Email is invalid.' } }),
    );

    component.onCreateSave({ firstName: 'J', lastName: 'D', dateOfBirth: '1990-04-12' });

    expect(notifications.added).toEqual([
      { severity: 'error', summary: 'Create failed', detail: 'The submitted data is invalid. Email is invalid.', life: 8000 },
    ]);
    expect(api.listCalls.length).toBe(callsBefore);
    expect(component.createSaving()).toBe(false);
  });

  it('Given_NewPatientButton_When_Clicked_Then_OpensDialogWithTranslatedTitleAndForm', async () => {
    await create();

    component.openCreate();
    await settle(50);

    const dialog = TestBed.inject(MatDialog);
    expect(dialog.openDialogs.length).toBe(1);
    const container = document.querySelector('mat-dialog-container');
    expect(container?.querySelector('h2')?.textContent).toContain('New patient');
    expect(container?.querySelector('app-patient-form')).not.toBeNull();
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
