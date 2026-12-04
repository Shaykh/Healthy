import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { Observable, firstValueFrom, of, throwError } from 'rxjs';

import { BreadcrumbService } from '../../../core/navigation/breadcrumb.service';
import { ConfirmOptions, ConfirmService } from '../../../shared/ui/confirm.service';
import { NotificationMessage, NotificationService } from '../../../shared/ui/notification.service';
import { HTTP_ERROR_EN, provideTestTransloco } from '../../../testing/transloco-testing';
import type { PatientResponse, PatientWriteRequest } from '../models/patient.models';
import { PatientApiService } from '../patient-api.service';
import { PatientDetailComponent } from './patient-detail.component';

const EN = {
  ...HTTP_ERROR_EN,
  patientDetail: {
    backToList: 'Back to list',
    loading: 'Loading patient…',
    back: 'Back',
    detailsCard: 'Details',
    dateOfBirth: 'Date of birth',
    email: 'Email',
    phone: 'Phone',
    lastActivity: 'Last activity',
    edit: 'Edit',
    delete: 'Delete',
    editCard: 'Edit patient',
    confirmDeleteMessage: 'Delete this patient? This cannot be undone.',
    confirmDeleteHeader: 'Confirm delete',
    toast: {
      refreshFailed: 'Refresh failed',
      updateSuccess: 'Patient updated',
      updateFailed: 'Update failed',
      deleteSuccess: 'Deleted',
      deleteDetail: 'Patient removed.',
      deleteFailed: 'Delete failed',
    },
  },
  patients: { form: { saveChanges: 'Save changes' } },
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
};

const PATIENT: PatientResponse = {
  id: 'p1',
  patientNumber: 'P-2026-0001',
  firstName: 'Jane',
  lastName: 'Doe',
  fullName: 'Jane Doe',
  dateOfBirth: '1990-04-12',
  email: 'jane@example.test',
  phoneNumber: null,
  lastActivityDate: '2026-11-27T08:00:00Z',
};

/** Faux service API (D2 : faux objet simple). */
class FakePatientApi {
  readonly deleted: string[] = [];
  readonly updated: { id: string; body: PatientWriteRequest }[] = [];
  deleteResult: Observable<void> = of(undefined);
  updateResult: Observable<PatientResponse> = of({ ...PATIENT, phoneNumber: '0102030405' });

  getById(): Observable<PatientResponse> {
    return of(PATIENT);
  }

  delete(id: string): Observable<void> {
    this.deleted.push(id);
    return this.deleteResult;
  }

  update(id: string, body: PatientWriteRequest): Observable<PatientResponse> {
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

/** Faux service de confirmation : enregistre les demandes, le test appelle `accept` ou ne fait rien (refus). */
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

describe('PatientDetailComponent', () => {
  let api: FakePatientApi;
  let notifications: FakeNotifications;
  let confirm: FakeConfirm;
  let router: FakeRouter;
  let fixture: ComponentFixture<PatientDetailComponent>;
  let component: PatientDetailComponent;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: PatientApiService, useValue: api },
        { provide: NotificationService, useValue: notifications },
        { provide: ConfirmService, useValue: confirm },
        { provide: Router, useValue: router },
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: of(convertToParamMap({ id: 'p1' })),
            snapshot: { paramMap: convertToParamMap({ id: 'p1' }) },
          },
        },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(PatientDetailComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  beforeEach(() => {
    api = new FakePatientApi();
    notifications = new FakeNotifications();
    confirm = new FakeConfirm();
    router = new FakeRouter();
  });

  it('Given_Route_When_Created_Then_ShowsPatientAndSetsBreadcrumbLabel', async () => {
    await create();

    expect(component.patient()?.fullName).toBe('Jane Doe');
    expect(TestBed.inject(BreadcrumbService).detailLabelReadonly()).toBe('Jane Doe');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('P-2026-0001');
  });

  it('Given_DeleteClicked_When_Confirming_Then_AsksTranslatedDangerConfirmation', async () => {
    await create();

    component.confirmDelete();

    expect(confirm.requests.length).toBe(1);
    const request = confirm.requests[0];
    expect(request.header).toBe('Confirm delete');
    expect(request.message).toBe('Delete this patient? This cannot be undone.');
    expect(request.icon).toBe('warning');
    expect(request.danger).toBe(true);
    expect(api.deleted).toEqual([]);
  });

  it('Given_ConfirmationNotAccepted_When_Confirming_Then_PatientIsNotDeleted', async () => {
    await create();

    component.confirmDelete();

    expect(api.deleted).toEqual([]);
    expect(router.navigated).toEqual([]);
    expect(notifications.added).toEqual([]);
  });

  it('Given_ConfirmationAccepted_When_DeleteSucceeds_Then_SuccessNotificationAndBackToList', async () => {
    await create();
    component.confirmDelete();

    confirm.requests[0].accept();

    expect(api.deleted).toEqual(['p1']);
    expect(notifications.added).toEqual([
      { severity: 'success', summary: 'Deleted', detail: 'Patient removed.' },
    ]);
    expect(router.navigated).toEqual([['/patients']]);
  });

  it('Given_ConfirmationAccepted_When_DeleteFails_Then_ErrorNotificationAndStaysOnPage', async () => {
    api.deleteResult = throwError(
      () => new HttpErrorResponse({ status: 409, error: { title: 'Conflict', detail: 'Patient has appointments.' } }),
    );
    await create();
    component.confirmDelete();

    confirm.requests[0].accept();

    expect(notifications.added).toEqual([
      { severity: 'error', summary: 'Delete failed', detail: 'Conflict with the current state of the data. Patient has appointments.', life: 8000 },
    ]);
    expect(router.navigated).toEqual([]);
  });

  it('Given_EditMode_When_SaveSucceeds_Then_UpdatesPatientNotifiesAndLeavesEditMode', async () => {
    await create();
    component.startEdit();
    const body: PatientWriteRequest = { firstName: 'Jane', lastName: 'Doe', dateOfBirth: '1990-04-12', phoneNumber: '0102030405' };

    component.onSave(body);

    expect(api.updated).toEqual([{ id: 'p1', body }]);
    expect(component.editMode()).toBe(false);
    expect(component.patient()?.phoneNumber).toBe('0102030405');
    expect(notifications.added).toEqual([
      { severity: 'success', summary: 'Patient updated', detail: 'Jane Doe' },
    ]);
  });

  it('Given_EditMode_When_SaveFails_Then_ErrorNotificationAndStaysInEditMode', async () => {
    api.updateResult = throwError(
      () => new HttpErrorResponse({ status: 400, error: { title: 'Bad Request', detail: 'Email is invalid.' } }),
    );
    await create();
    component.startEdit();

    component.onSave({ firstName: 'J', lastName: 'D', dateOfBirth: '1990-04-12' });

    expect(component.editMode()).toBe(true);
    expect(notifications.added).toEqual([
      { severity: 'error', summary: 'Update failed', detail: 'The submitted data is invalid. Email is invalid.', life: 8000 },
    ]);
  });
});
