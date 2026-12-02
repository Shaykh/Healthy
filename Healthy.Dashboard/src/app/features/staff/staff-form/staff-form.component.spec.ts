import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { provideTestTransloco } from '../../../testing/transloco-testing';
import { StaffType } from '../models/staff.models';
import type { StaffResponse, StaffWriteRequest } from '../models/staff.models';
import { StaffFormComponent } from './staff-form.component';

const EN = {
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
    maxLength: 'At most {{max}} characters',
    cancel: 'Cancel',
    scheduleLegend: 'Schedule',
    scheduleHint: 'Weekly slots',
    addSlot: 'Add slot',
    removeSlot: 'Remove slot',
    dayOfWeek: 'Day',
    startTime: 'Start',
    endTime: 'End',
    day0: 'Sunday',
    day1: 'Monday',
    day2: 'Tuesday',
    day3: 'Wednesday',
    day4: 'Thursday',
    day5: 'Friday',
    day6: 'Saturday',
    departmentRequiredMedical: 'Department is required for medical staff.',
  },
};

const member: StaffResponse = {
  id: '1',
  employeeNumber: 'S-1',
  firstName: 'John',
  lastName: 'Smith',
  fullName: 'John Smith',
  staffType: StaffType.Medical,
  role: 'doctor',
  department: 'Cardiology',
  specialties: ['Cardiology', 'Echo'],
  schedule: [{ dayOfWeek: 2, startTime: '08:30:00', endTime: '12:00:00' }],
  email: null,
  phoneNumber: null,
};

/** Laisse les événements et la détection de changements (zoneless) se terminer. */
const settle = async (fixture: ComponentFixture<unknown>): Promise<void> => {
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
};

describe('StaffFormComponent', () => {
  let fixture: ComponentFixture<StaffFormComponent>;
  let el: HTMLElement;
  let saved: StaffWriteRequest[];

  const field = (name: string): HTMLInputElement =>
    el.querySelector(`[formcontrolname="${name}"]`) as HTMLInputElement;
  const submitButton = (): HTMLButtonElement => el.querySelector('button[type="submit"]') as HTMLButtonElement;
  const errors = (): string[] =>
    Array.from(el.querySelectorAll('mat-error')).map((e) => e.textContent?.trim() ?? '');
  const banner = (): HTMLElement | null => el.querySelector('[role="alert"]');
  const slotRows = (): NodeListOf<Element> => el.querySelectorAll('.staff-form__schedule-row');
  const slotField = (name: string): HTMLInputElement =>
    slotRows()[0].querySelector(`[formcontrolname="${name}"]`) as HTMLInputElement;
  const buttonByText = (text: string): HTMLButtonElement =>
    Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.includes(text)) as HTMLButtonElement;

  const type = async (name: string, value: string): Promise<void> => {
    const input = field(name);
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle(fixture);
  };
  const blur = async (name: string): Promise<void> => {
    field(name).dispatchEvent(new Event('blur'));
    await settle(fixture);
  };
  const choose = async (name: string, value: string): Promise<void> => {
    const select = field(name);
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await settle(fixture);
  };

  const create = async (inputs: { staff?: StaffResponse | null } = {}): Promise<void> => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: EN })] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(StaffFormComponent);
    el = fixture.nativeElement as HTMLElement;
    saved = [];
    fixture.componentInstance.save.subscribe((b) => saved.push(b));
    fixture.componentRef.setInput('submitLabel', 'Create');
    if (inputs.staff !== undefined) {
      fixture.componentRef.setInput('staff', inputs.staff);
    }
    await settle(fixture);
  };

  const fillRequired = async (): Promise<void> => {
    await type('firstName', ' John ');
    await type('lastName', 'Smith');
    await type('role', 'nurse');
  };

  it('Given_EmptyForm_When_Rendered_Then_SubmitDisabledAndNoErrorOrBanner', async () => {
    await create();

    expect(submitButton().disabled).toBe(true);
    expect(errors()).toEqual([]);
    expect(banner()).toBeNull();
  });

  it('Given_EmptyRequiredField_When_Blurred_Then_TranslatedRequiredMessageShown', async () => {
    await create();

    await blur('role');

    expect(errors()).toEqual(['Required']);
  });

  it('Given_InvalidEmail_When_Blurred_Then_InvalidEmailMessageShown', async () => {
    await create();

    await type('email', 'not-an-email');
    await blur('email');

    expect(errors()).toContain('Invalid email');
  });

  // AN-08-01 : limites alignées sur CreateStaffCommandValidator (prénom, nom, rôle et service 100, e-mail 255,
  // téléphone 50), avec un message de longueur traduit au lieu du message « obligatoire ».
  it.each([
    ['firstName', 100],
    ['lastName', 100],
    ['role', 100],
    ['department', 100],
    ['phoneNumber', 50],
  ])('Given_%s_AboveApiLimit_When_Blurred_Then_MaxLengthMessageShownAndSubmitDisabled', async (name, max) => {
    await create();
    await fillRequired();

    await type(name, 'A'.repeat(max + 1));
    await blur(name);

    expect(errors()).toEqual([`At most ${max} characters`]);
    expect(submitButton().disabled).toBe(true);
  });

  it('Given_Email_AboveApiLimit_When_Blurred_Then_MaxLengthMessageShownAndSubmitDisabled', async () => {
    await create();
    await fillRequired();

    await type('email', `${'a'.repeat(244)}@example.test`);
    await blur('email');

    expect(errors()).toEqual(['At most 255 characters']);
    expect(submitButton().disabled).toBe(true);
  });

  it('Given_TextFields_AtApiLimit_When_Rendered_Then_SubmitEnabled', async () => {
    await create();
    await fillRequired();

    await type('firstName', 'A'.repeat(100));
    await type('lastName', 'B'.repeat(100));
    await type('role', 'C'.repeat(100));
    await type('department', 'D'.repeat(100));

    expect(errors()).toEqual([]);
    expect(submitButton().disabled).toBe(false);
  });

  it('Given_MedicalWithoutDepartment_When_FormTouched_Then_AlertBannerShownAndSubmitDisabled', async () => {
    await create();
    await fillRequired();

    await choose('staffType', String(StaffType.Medical));
    await blur('role');

    expect(banner()?.textContent?.trim()).toBe('Department is required for medical staff.');
    expect(submitButton().disabled).toBe(true);
  });

  it('Given_MedicalBanner_When_DepartmentFilled_Then_BannerGoneAndSubmitEnabled', async () => {
    await create();
    await fillRequired();
    await choose('staffType', String(StaffType.Medical));
    await blur('role');

    await type('department', 'Cardiology');

    expect(banner()).toBeNull();
    expect(submitButton().disabled).toBe(false);
  });

  it('Given_NonMedicalWithoutDepartment_When_FormTouched_Then_NoBanner', async () => {
    await create();
    await fillRequired();

    await blur('role');

    expect(banner()).toBeNull();
    expect(submitButton().disabled).toBe(false);
  });

  it('Given_NoSlot_When_AddSlotClicked_Then_RowWithDefaultTimesAppears', async () => {
    await create();

    buttonByText('Add slot').click();
    await settle(fixture);

    expect(slotRows().length).toBe(1);
    expect(slotField('startTime').value).toBe('09:00');
    expect(slotField('endTime').value).toBe('17:00');
  });

  it('Given_TwoSlots_When_FirstRemoved_Then_OneRowLeft', async () => {
    await create();
    buttonByText('Add slot').click();
    buttonByText('Add slot').click();
    await settle(fixture);
    expect(slotRows().length).toBe(2);

    (el.querySelector('button.staff-form__remove') as HTMLButtonElement).click();
    await settle(fixture);

    expect(slotRows().length).toBe(1);
  });

  it('Given_ValidValuesAndSlot_When_Submitted_Then_SaveEmitsNormalizedBody', async () => {
    await create();
    await fillRequired();
    await type('specialtiesText', 'Cardiology\n Echo \n');
    buttonByText('Add slot').click();
    await settle(fixture);

    submitButton().click();
    await settle(fixture);

    expect(saved).toEqual([
      {
        firstName: 'John',
        lastName: 'Smith',
        staffType: StaffType.NonMedical,
        role: 'nurse',
        department: null,
        specialties: ['Cardiology', 'Echo'],
        schedule: [{ dayOfWeek: 1, startTime: '09:00:00', endTime: '17:00:00' }],
        email: null,
        phoneNumber: null,
      },
    ]);
  });

  it('Given_ExistingStaff_When_Set_Then_FieldsAndSlotsArePopulated', async () => {
    await create({ staff: member });

    expect(field('firstName').value).toBe('John');
    expect(field('department').value).toBe('Cardiology');
    expect(slotRows().length).toBe(1);
    expect(slotField('startTime').value).toBe('08:30');
    expect(submitButton().disabled).toBe(false);
  });

  it('Given_SavingInput_When_Rendered_Then_SubmitDisabledAndSpinnerShown', async () => {
    await create({ staff: member });

    fixture.componentRef.setInput('saving', true);
    await settle(fixture);

    expect(submitButton().disabled).toBe(true);
    expect(submitButton().querySelector('mat-progress-spinner')).not.toBeNull();
  });
});
