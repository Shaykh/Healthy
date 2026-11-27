import {
  Component,
  effect,
  inject,
  input,
  output,
  ChangeDetectionStrategy
} from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoPipe } from '@jsverse/transloco';

import { FORM_FIELD_DEFAULTS } from '../../../shared/ui/form-field-defaults';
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
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    TranslocoPipe,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './patient-form.component.html',
  changeDetection: ChangeDetectionStrategy.Eager,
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
