import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { PatientProfile, PatientSummary, SupportPatientAccount } from '@healthy/shared/api';
import { HTTP_ERROR_EN, provideTestTransloco } from '@healthy/shared/i18n';
import { ConfirmService, NotificationService, type ConfirmOptions, type NotificationMessage } from '@healthy/shared/ui';
import { SupportService } from '../support.service';
import { SupportPatientSearchComponent } from './support-patient-search.component';

class FakeSupport {
  summaries: PatientSummary[] = [];
  account: SupportPatientAccount = { id: 'a1', firstName: 'Awa', lastName: 'Traoré', phoneMasked: '+225 ** ** ** 01', status: 'active', dependentsCount: 2 };
  searchError: unknown = null;
  changeError: unknown = null;
  readonly searched: string[] = [];
  readonly fetched: string[] = [];
  readonly changes: { id: string; phone: string; check: string }[] = [];
  searchPatients(phone: string): Promise<PatientSummary[]> {
    this.searched.push(phone);
    return this.searchError ? Promise.reject(this.searchError) : Promise.resolve(this.summaries);
  }
  getPatientAccount(id: string): Promise<SupportPatientAccount> {
    this.fetched.push(id);
    return Promise.resolve(this.account);
  }
  changePatientPhone(id: string, phone: string, check: string): Promise<PatientProfile> {
    this.changes.push({ id, phone, check });
    return this.changeError ? Promise.reject(this.changeError) : Promise.resolve({});
  }
}

class FakeNotifications {
  readonly added: NotificationMessage[] = [];
  add(message: NotificationMessage): void {
    this.added.push(message);
  }
}

class FakeConfirm {
  accept = true;
  last: ConfirmOptions | null = null;
  confirm(options: ConfirmOptions): void {
    this.last = options;
    if (this.accept) {
      options.accept();
    } else {
      options.reject?.();
    }
  }
}

const EN = {
  ...HTTP_ERROR_EN,
  errors: { patient: { phone_already_used: 'Phone already used', invalid_phone: 'Invalid phone number' } },
  supportPatients: {
    title: 'Patient accounts',
    phoneLabel: 'Phone (E.164)',
    phoneHint: 'International format, e.g. +2250700000001',
    phoneRequired: 'Phone required',
    phoneInvalid: 'Invalid phone',
    search: 'Search',
    noResult: 'No patient account',
    errorTitle: 'Patient support',
    view: 'View record',
    status: { active: 'Active', deletion_pending: 'Deletion pending' },
    change: { open: 'Change phone', newPhone: 'New phone', identityCheck: 'Identity elements checked', identityCheckRequired: 'Required', submit: 'Change', cancel: 'Cancel',
      confirmHeader: 'Confirm', confirmMessage: 'Change to {{phone}}?', successTitle: 'Done', success: 'Phone changed', errorTitle: 'Change failed' },
  },
};

const summary: PatientSummary = { id: 'a1', displayName: 'Awa Traoré', phoneMasked: '+225 ** ** ** 01', status: 'active' };

describe('SupportPatientSearchComponent', () => {
  let api: FakeSupport;
  let notifications: FakeNotifications;
  let confirm: FakeConfirm;
  let component: SupportPatientSearchComponent;
  let fixture: ReturnType<typeof TestBed.createComponent<SupportPatientSearchComponent>>;
  let el: HTMLElement;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: SupportService, useValue: api },
        { provide: NotificationService, useValue: notifications },
        { provide: ConfirmService, useValue: confirm },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(SupportPatientSearchComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
    el = fixture.nativeElement as HTMLElement;
  };

  const search = async (phone: string): Promise<void> => {
    component.phone.setValue(phone);
    await component.search();
    await fixture.whenStable();
  };

  const open = async (): Promise<void> => {
    await search('+2250700000001');
    await component.view('a1');
    await fixture.whenStable();
  };

  beforeEach(() => {
    api = new FakeSupport();
    notifications = new FakeNotifications();
    confirm = new FakeConfirm();
  });

  it('Given_NoSearchYet_When_Rendered_Then_NoResultHiddenAndHintShown', async () => {
    await create();

    expect(el.querySelector('[data-testid="no-result"]')).toBeNull();
    expect(el.textContent).toContain('International format');
  });

  it('Given_InvalidPhone_When_Searched_Then_BlockedAndNoCall', async () => {
    await create();

    await search('0700000001');

    expect(api.searched).toEqual([]);
    expect(component.phone.hasError('pattern')).toBe(true);
  });

  it('Given_EmptyPhone_When_Searched_Then_BlockedAndNoCall', async () => {
    await create();

    await search('');

    expect(api.searched).toEqual([]);
    expect(component.phone.hasError('required')).toBe(true);
  });

  it('Given_ValidPhoneWithoutAccount_When_Searched_Then_ShowsNoResult', async () => {
    await create();

    await search('+2250700000001');

    expect(api.searched).toEqual(['+2250700000001']);
    expect(el.querySelector('[data-testid="no-result"]')).not.toBeNull();
  });

  it('Given_ExistingAccount_When_Searched_Then_ShowsMaskedPhoneOnly', async () => {
    api.summaries = [summary];
    await create();

    await search('+2250700000001');

    const row = el.querySelector('[data-testid="patient-result"]')!;
    expect(row.textContent).toContain('Awa Traoré');
    expect(row.textContent).toContain('** ** 01');
    expect(row.textContent).not.toContain('+2250700000001');
  });

  it('Given_SearchRejectedWith400_When_Searched_Then_ErrorNotificationAndNoResultHidden', async () => {
    api.searchError = new HttpErrorResponse({ status: 400, error: { code: 'patient.invalid_phone' } });
    await create();

    await search('+2250700000001');

    expect(notifications.added[0].severity).toBe('error');
    expect(el.querySelector('[data-testid="no-result"]')).toBeNull();
  });

  it('Given_Result_When_ViewRecord_Then_ShowsTheCardWithMaskedPhoneAndStatus', async () => {
    api.summaries = [summary];
    await create();

    await open();

    expect(api.fetched).toEqual(['a1']);
    const card = el.querySelector('[data-testid="patient-account"]')!;
    expect(card.textContent).toContain('Awa Traoré'.split(' ')[0]);
    expect(card.textContent).toContain('** ** 01');
    expect(card.textContent).toContain('Active');
  });

  it('Given_Card_When_Rendered_Then_ChangeFormHiddenUntilRequested', async () => {
    await create();
    await open();

    expect(el.querySelector('[data-testid="change-form"]')).toBeNull();

    component.openChange();
    await fixture.whenStable();

    expect(el.querySelector('[data-testid="change-form"]')).not.toBeNull();
  });

  it('Given_NoIdentityCheck_When_Submitted_Then_BlockedNoConfirmationNoCall', async () => {
    await create();
    await open();
    component.openChange();
    component.newPhone.setValue('+2250700000002');

    await component.submitChange();

    expect(confirm.last).toBeNull();
    expect(api.changes).toEqual([]);
    expect(component.identityCheck.hasError('required')).toBe(true);
  });

  it('Given_InvalidNewPhone_When_Submitted_Then_Blocked', async () => {
    await create();
    await open();
    component.openChange();
    component.newPhone.setValue('12');
    component.identityCheck.setValue('Pièce d’identité');

    await component.submitChange();

    expect(api.changes).toEqual([]);
  });

  it('Given_ConfirmationRefused_When_Submitted_Then_NoChange', async () => {
    confirm.accept = false;
    await create();
    await open();
    component.openChange();
    component.newPhone.setValue('+2250700000002');
    component.identityCheck.setValue('Pièce d’identité');

    await component.submitChange();

    expect(confirm.last?.message).toContain('+2250700000002');
    expect(api.changes).toEqual([]);
  });

  it('Given_ConfirmedChange_When_Submitted_Then_ChangesClosesFormAndShowsSuccess', async () => {
    await create();
    await open();
    component.openChange();
    component.newPhone.setValue('+2250700000002');
    component.identityCheck.setValue('Pièce d’identité');

    await component.submitChange();
    await fixture.whenStable();

    expect(api.changes).toEqual([{ id: 'a1', phone: '+2250700000002', check: 'Pièce d’identité' }]);
    expect(notifications.added[0].severity).toBe('success');
    expect(el.querySelector('[data-testid="change-form"]')).toBeNull();
    expect(api.fetched).toEqual(['a1', 'a1']);
  });

  it('Given_PhoneAlreadyUsed409_When_Submitted_Then_TranslatedErrorShownInTheFormAndFormStaysOpen', async () => {
    api.changeError = new HttpErrorResponse({ status: 409, error: { code: 'patient.phone_already_used' } });
    await create();
    await open();
    component.openChange();
    component.newPhone.setValue('+2250700000002');
    component.identityCheck.setValue('Pièce d’identité');

    await component.submitChange();
    await fixture.whenStable();

    expect(el.querySelector('[data-testid="change-error"]')?.textContent).toContain('Phone already used');
    expect(el.querySelector('[data-testid="change-form"]')).not.toBeNull();
    expect(notifications.added[0].severity).toBe('error');
  });

  it('Given_OpenForm_When_Cancelled_Then_FormClosedAndFieldsReset', async () => {
    await create();
    await open();
    component.openChange();
    component.newPhone.setValue('+2250700000002');

    component.cancelChange();
    await fixture.whenStable();

    expect(el.querySelector('[data-testid="change-form"]')).toBeNull();
    expect(component.newPhone.value).toBe('');
  });

  it('Given_DeletionPendingAccount_When_Viewed_Then_StatusBadgeShowsPending', async () => {
    api.account = { ...api.account, status: 'deletion_pending' };
    await create();
    await open();

    expect(el.querySelector('[data-testid="patient-account"]')?.textContent).toContain('Deletion pending');
  });
});
