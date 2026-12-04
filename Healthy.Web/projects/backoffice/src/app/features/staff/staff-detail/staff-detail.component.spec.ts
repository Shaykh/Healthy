import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { Observable, firstValueFrom, of, throwError } from 'rxjs';

import { BreadcrumbService } from '../../../core/navigation/breadcrumb.service';
import { ConfirmOptions, ConfirmService } from '../../../shared/ui/confirm.service';
import { NotificationMessage, NotificationService } from '../../../shared/ui/notification.service';
import { HTTP_ERROR_EN, provideTestTransloco } from '../../../testing/transloco-testing';
import { StaffType } from '../models/staff.models';
import type { StaffResponse, StaffWriteRequest } from '../models/staff.models';
import { StaffApiService } from '../staff-api.service';
import { StaffDetailComponent } from './staff-detail.component';

const EN = {
  ...HTTP_ERROR_EN,
  staff: { table: { typeMedical: 'Medical', typeNonMedical: 'Non-medical' }, form: { saveChanges: 'Save changes' } },
  staffDetail: {
    backToList: 'Back to list',
    loading: 'Loading…',
    back: 'Back',
    detailsCard: 'Details',
    staffType: 'Type',
    role: 'Role',
    department: 'Department',
    email: 'Email',
    phone: 'Phone',
    specialties: 'Specialties',
    schedule: 'Schedule',
    edit: 'Edit',
    delete: 'Delete',
    editCard: 'Edit staff member',
    invalidRoute: 'Invalid route.',
    confirmDeleteMessage: 'Delete this staff member? This cannot be undone.',
    confirmDeleteHeader: 'Confirm delete',
    toast: {
      refreshFailed: 'Refresh failed',
      updateSuccess: 'Staff member updated',
      updateFailed: 'Update failed',
      deleteSuccess: 'Deleted',
      deleteDetail: 'Staff member removed.',
      deleteFailed: 'Delete failed',
    },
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
    day1: 'Monday',
    departmentRequiredMedical: 'Department is required for medical staff.',
  },
};

const MEMBER: StaffResponse = {
  id: 's1',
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

/** Faux service API (D2 : faux objet simple). */
class FakeStaffApi {
  readonly deleted: string[] = [];
  readonly updated: { id: string; body: StaffWriteRequest }[] = [];
  deleteResult: Observable<void> = of(undefined);
  updateResult: Observable<StaffResponse> = of({ ...MEMBER, role: 'surgeon' });

  getById(): Observable<StaffResponse> {
    return of(MEMBER);
  }

  delete(id: string): Observable<void> {
    this.deleted.push(id);
    return this.deleteResult;
  }

  update(id: string, body: StaffWriteRequest): Observable<StaffResponse> {
    this.updated.push({ id, body });
    return this.updateResult;
  }
}

class FakeNotifications {
  readonly added: NotificationMessage[] = [];
  add(message: NotificationMessage): void {
    this.added.push(message);
  }
}

class FakeConfirm {
  readonly requests: ConfirmOptions[] = [];
  confirm(options: ConfirmOptions): void {
    this.requests.push(options);
  }
}

class FakeRouter {
  readonly navigated: unknown[][] = [];
  navigate(commands: unknown[]): Promise<boolean> {
    this.navigated.push(commands);
    return Promise.resolve(true);
  }
}

describe('StaffDetailComponent', () => {
  let api: FakeStaffApi;
  let notifications: FakeNotifications;
  let confirm: FakeConfirm;
  let router: FakeRouter;
  let fixture: ComponentFixture<StaffDetailComponent>;
  let component: StaffDetailComponent;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: StaffApiService, useValue: api },
        { provide: NotificationService, useValue: notifications },
        { provide: ConfirmService, useValue: confirm },
        { provide: Router, useValue: router },
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: of(convertToParamMap({ id: 's1' })),
            snapshot: { paramMap: convertToParamMap({ id: 's1' }) },
          },
        },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(StaffDetailComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  beforeEach(() => {
    api = new FakeStaffApi();
    notifications = new FakeNotifications();
    confirm = new FakeConfirm();
    router = new FakeRouter();
  });

  it('Given_Route_When_Created_Then_ShowsMemberAndSetsBreadcrumbLabel', async () => {
    await create();

    expect(component.staff()?.fullName).toBe('John Smith');
    expect(TestBed.inject(BreadcrumbService).detailLabelReadonly()).toBe('John Smith');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('S-2026-0001');
  });

  it('Given_Schedule_When_Rendered_Then_RowsShowTranslatedDayAndTimes', async () => {
    await create();

    expect(component.scheduleRows()).toEqual([{ dayKey: 'staffForm.day1', start: '08:00:00', end: '16:00:00' }]);
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Monday');
    expect(text).toContain('08:00:00');
  });

  it('Given_DeleteClicked_When_Confirming_Then_AsksTranslatedDangerConfirmation', async () => {
    await create();

    component.confirmDelete();

    expect(confirm.requests.length).toBe(1);
    const request = confirm.requests[0];
    expect(request.header).toBe('Confirm delete');
    expect(request.message).toBe('Delete this staff member? This cannot be undone.');
    expect(request.icon).toBe('warning');
    expect(request.danger).toBe(true);
    expect(api.deleted).toEqual([]);
  });

  it('Given_ConfirmationAccepted_When_DeleteSucceeds_Then_SuccessNotificationAndBackToList', async () => {
    await create();
    component.confirmDelete();

    confirm.requests[0].accept();

    expect(api.deleted).toEqual(['s1']);
    expect(notifications.added).toEqual([
      { severity: 'success', summary: 'Deleted', detail: 'Staff member removed.' },
    ]);
    expect(router.navigated).toEqual([['/staff']]);
  });

  it('Given_ConfirmationAccepted_When_DeleteFails_Then_ErrorNotificationAndStaysOnPage', async () => {
    api.deleteResult = throwError(
      () => new HttpErrorResponse({ status: 409, error: { title: 'Conflict', detail: 'Member has appointments.' } }),
    );
    await create();
    component.confirmDelete();

    confirm.requests[0].accept();

    expect(notifications.added).toEqual([
      { severity: 'error', summary: 'Delete failed', detail: 'Conflict with the current state of the data. Member has appointments.', life: 8000 },
    ]);
    expect(router.navigated).toEqual([]);
  });

  it('Given_EditMode_When_SaveSucceeds_Then_UpdatesMemberNotifiesAndLeavesEditMode', async () => {
    await create();
    component.startEdit();
    const body = { firstName: 'John', lastName: 'Smith', role: 'surgeon' } as StaffWriteRequest;

    component.onSave(body);

    expect(api.updated).toEqual([{ id: 's1', body }]);
    expect(component.editMode()).toBe(false);
    expect(component.staff()?.role).toBe('surgeon');
    expect(notifications.added).toEqual([
      { severity: 'success', summary: 'Staff member updated', detail: 'John Smith' },
    ]);
  });

  it('Given_EditMode_When_SaveFails_Then_ErrorNotificationAndStaysInEditMode', async () => {
    api.updateResult = throwError(
      () => new HttpErrorResponse({ status: 400, error: { title: 'Bad Request', detail: 'Role is invalid.' } }),
    );
    await create();
    component.startEdit();

    component.onSave({ firstName: 'J' } as StaffWriteRequest);

    expect(component.editMode()).toBe(true);
    expect(notifications.added).toEqual([
      { severity: 'error', summary: 'Update failed', detail: 'The submitted data is invalid. Role is invalid.', life: 8000 },
    ]);
  });
});
