import {
  Component,
  effect,
  inject,
  input,
  output,
} from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';

import type { PatientResponse, PatientWriteRequest } from '../models/patient.models';

/** Email format only when non-empty (avoids edge cases with Validators.email + empty string). */
function optionalEmail(): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const v = (control.value as string | null | undefined)?.trim() ?? '';
    if (!v) {
      return null;
    }
    return Validators.email(control);
  };
}

@Component({
  selector: 'app-patient-form',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, TranslocoPipe],
  templateUrl: './patient-form.component.html',
  styleUrl: './patient-form.component.scss',
})
export class PatientFormComponent {
  private readonly fb = inject(FormBuilder);

  /** When set, form is populated for edit. */
  readonly patient = input<PatientResponse | null>(null);
  readonly saving = input(false);
  readonly submitLabel = input('Save');

  readonly save = output<PatientWriteRequest>();
  readonly cancelled = output<void>();

  readonly form = this.fb.nonNullable.group({
    firstName: ['', [Validators.required, Validators.maxLength(200)]],
    lastName: ['', [Validators.required, Validators.maxLength(200)]],
    dateOfBirth: ['', Validators.required],
    email: ['', optionalEmail()],
    phoneNumber: ['', Validators.maxLength(50)],
  });

  constructor() {
    effect(() => {
      const p = this.patient();
      if (p) {
        this.form.patchValue({
          firstName: p.firstName,
          lastName: p.lastName,
          dateOfBirth: p.dateOfBirth,
          email: p.email ?? '',
          phoneNumber: p.phoneNumber ?? '',
        });
      } else {
        this.form.reset({
          firstName: '',
          lastName: '',
          dateOfBirth: '',
          email: '',
          phoneNumber: '',
        });
      }
    });
  }

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const body: PatientWriteRequest = {
      firstName: v.firstName.trim(),
      lastName: v.lastName.trim(),
      dateOfBirth: v.dateOfBirth,
      email: v.email.trim() || null,
      phoneNumber: v.phoneNumber.trim() || null,
    };
    this.save.emit(body);
  }

  cancel(): void {
    this.cancelled.emit();
  }
}
