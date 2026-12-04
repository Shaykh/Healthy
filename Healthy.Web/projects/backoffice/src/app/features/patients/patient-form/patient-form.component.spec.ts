import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { provideTestTransloco } from '../../../testing/transloco-testing';
import type { PatientResponse, PatientWriteRequest } from '../models/patient.models';
import { PatientFormComponent } from './patient-form.component';

const EN = {
  patientForm: {
    firstName: 'First name *',
    lastName: 'Last name *',
    dateOfBirth: 'Date of birth *',
    email: 'Email',
    phone: 'Phone',
    required: 'Required',
    invalidEmail: 'Invalid email',
    maxLength: 'At most {{max}} characters',
    cancel: 'Cancel',
  },
};

const patient: PatientResponse = {
  id: '1',
  patientNumber: 'P-1',
  firstName: 'Jane',
  lastName: 'Doe',
  fullName: 'Jane Doe',
  dateOfBirth: '1990-04-12',
  email: 'jane@example.test',
  phoneNumber: null,
  lastActivityDate: '2026-11-27T08:00:00Z',
};

/** Laisse les événements et la détection de changements (zoneless) se terminer. */
const settle = async (fixture: ComponentFixture<unknown>): Promise<void> => {
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
};

describe('PatientFormComponent', () => {
  let fixture: ComponentFixture<PatientFormComponent>;
  let el: HTMLElement;
  let saved: PatientWriteRequest[];
  let cancelled: number;

  const field = (name: string): HTMLInputElement =>
    el.querySelector(`[formcontrolname="${name}"]`) as HTMLInputElement;
  const submitButton = (): HTMLButtonElement => el.querySelector('button[type="submit"]') as HTMLButtonElement;
  const errors = (): string[] =>
    Array.from(el.querySelectorAll('mat-error')).map((e) => e.textContent?.trim() ?? '');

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

  const create = async (inputs: { patient?: PatientResponse | null; saving?: boolean } = {}): Promise<void> => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: EN })] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(PatientFormComponent);
    el = fixture.nativeElement as HTMLElement;
    saved = [];
    cancelled = 0;
    fixture.componentInstance.save.subscribe((b) => saved.push(b));
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);
    fixture.componentRef.setInput('submitLabel', 'Create');
    if (inputs.patient !== undefined) {
      fixture.componentRef.setInput('patient', inputs.patient);
    }
    if (inputs.saving !== undefined) {
      fixture.componentRef.setInput('saving', inputs.saving);
    }
    await settle(fixture);
  };

  const fillRequired = async (): Promise<void> => {
    await type('firstName', '  Jane ');
    await type('lastName', 'Doe');
    await type('dateOfBirth', '1990-04-12');
  };

  it('Given_EmptyForm_When_Rendered_Then_SubmitDisabledAndNoErrorShown', async () => {
    await create();

    expect(submitButton().disabled).toBe(true);
    expect(errors()).toEqual([]);
  });

  it('Given_EmptyRequiredField_When_Blurred_Then_TranslatedRequiredMessageShown', async () => {
    await create();

    await blur('firstName');

    expect(errors()).toEqual(['Required']);
  });

  it('Given_InvalidEmail_When_Blurred_Then_InvalidEmailMessageShown', async () => {
    await create();

    await type('email', 'not-an-email');
    await blur('email');

    expect(errors()).toEqual(['Invalid email']);
  });

  it('Given_BlankEmail_When_Blurred_Then_NoEmailError', async () => {
    await create();

    await type('email', '   ');
    await blur('email');

    expect(errors()).toEqual([]);
  });

  // AN-08-01 : limites alignées sur CreatePatientCommandValidator (prénom et nom 100, e-mail 255, téléphone 50),
  // avec un message de longueur traduit au lieu du message « obligatoire ».
  it.each([
    ['firstName', 100],
    ['lastName', 100],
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

  it('Given_FirstNameAndLastName_AtApiLimit_When_Rendered_Then_SubmitEnabled', async () => {
    await create();
    await fillRequired();

    await type('firstName', 'A'.repeat(100));
    await type('lastName', 'B'.repeat(100));

    expect(errors()).toEqual([]);
    expect(submitButton().disabled).toBe(false);
  });

  it('Given_RequiredFieldsFilled_When_Rendered_Then_SubmitEnabled', async () => {
    await create();

    await fillRequired();

    expect(submitButton().disabled).toBe(false);
  });

  it('Given_ValidValues_When_Submitted_Then_SaveEmitsTrimmedBodyWithNullOptionals', async () => {
    await create();
    await fillRequired();

    submitButton().click();
    await settle(fixture);

    expect(saved).toEqual([
      { firstName: 'Jane', lastName: 'Doe', dateOfBirth: '1990-04-12', email: null, phoneNumber: null },
    ]);
  });

  it('Given_Saving_When_Rendered_Then_SubmitDisabledAndSpinnerShown', async () => {
    await create({ saving: true });
    await fillRequired();

    expect(submitButton().disabled).toBe(true);
    expect(submitButton().querySelector('mat-progress-spinner')).not.toBeNull();
  });

  it('Given_ExistingPatient_When_Set_Then_FieldsArePopulatedAndSubmitEnabled', async () => {
    await create({ patient });

    expect(field('firstName').value).toBe('Jane');
    expect(field('email').value).toBe('jane@example.test');
    expect(submitButton().disabled).toBe(false);
  });

  it('Given_CancelButton_When_Clicked_Then_CancelledEmitted', async () => {
    await create();

    (el.querySelector('button[type="button"]') as HTMLButtonElement).click();

    expect(cancelled).toBe(1);
  });
});
