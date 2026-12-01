import {
  Component,
  DestroyRef,
  effect,
  inject,
  input,
  output
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormArray,
  FormBuilder,
  FormGroup,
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
import {
  StaffType,
  type StaffResponse,
  type StaffScheduleEntryDto,
  type StaffWriteRequest,
} from '../models/staff.models';

function optionalEmail(): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const v = (control.value as string | null | undefined)?.trim() ?? '';
    if (!v) {
      return null;
    }
    return Validators.email(control);
  };
}

function departmentRequiredForMedical(): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null => {
    const raw = group.get('staffType')?.value;
    const staffType = typeof raw === 'string' ? Number(raw) : (raw as number | undefined);
    const dept = (group.get('department')?.value as string | undefined)?.trim() ?? '';
    if (staffType === StaffType.Medical && !dept) {
      return { departmentRequired: true };
    }
    return null;
  };
}

function trimTimeForInput(iso: string): string {
  if (!iso) {
    return '09:00';
  }
  const m = /^(\d{2}:\d{2})/.exec(iso);
  return m ? m[1] : iso.slice(0, 5);
}

function normalizeTimeForApi(t: string): string {
  const v = t?.trim() ?? '';
  if (!v) {
    return '00:00:00';
  }
  if (/^\d{2}:\d{2}$/.test(v)) {
    return `${v}:00`;
  }
  return v;
}

/**
 * Longueurs maximales des champs, alignées sur `CreateStaffCommandValidator` et `UpdateStaffCommandValidator`
 * de l'API Staff (AN-08-01) : une saisie trop longue est arrêtée dans le formulaire, avec un message traduit.
 */
export const STAFF_FIELD_MAX_LENGTHS = {
  firstName: 100,
  lastName: 100,
  role: 100,
  department: 100,
  email: 255,
  phoneNumber: 50,
} as const;

@Component({
  selector: 'app-staff-form',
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
  templateUrl: './staff-form.component.html',
  styleUrl: './staff-form.component.scss',
})
export class StaffFormComponent {
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  readonly staff = input<StaffResponse | null>(null);
  readonly saving = input(false);
  readonly submitLabel = input('Save');

  readonly save = output<StaffWriteRequest>();
  readonly cancelled = output<void>();

  readonly StaffType = StaffType;

  /** Longueurs maximales, exposées au gabarit pour le message d'erreur. */
  readonly maxLengths = STAFF_FIELD_MAX_LENGTHS;

  readonly form = this.fb.group(
    {
      firstName: ['', [Validators.required, Validators.maxLength(STAFF_FIELD_MAX_LENGTHS.firstName)]],
      lastName: ['', [Validators.required, Validators.maxLength(STAFF_FIELD_MAX_LENGTHS.lastName)]],
      staffType: [StaffType.NonMedical, Validators.required],
      role: ['', [Validators.required, Validators.maxLength(STAFF_FIELD_MAX_LENGTHS.role)]],
      department: ['', Validators.maxLength(STAFF_FIELD_MAX_LENGTHS.department)],
      specialtiesText: [''],
      email: ['', [optionalEmail(), Validators.maxLength(STAFF_FIELD_MAX_LENGTHS.email)]],
      phoneNumber: ['', Validators.maxLength(STAFF_FIELD_MAX_LENGTHS.phoneNumber)],
      scheduleRows: this.fb.array<FormGroup>([]),
    },
    { validators: departmentRequiredForMedical() },
  );

  constructor() {
    this.form
      .get('staffType')
      ?.valueChanges.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.form.updateValueAndValidity({ emitEvent: false }));

    effect(() => {
      const s = this.staff();
      const rows = this.scheduleRows;
      while (rows.length) {
        rows.removeAt(0);
      }
      if (s) {
        this.form.patchValue({
          firstName: s.firstName,
          lastName: s.lastName,
          staffType: s.staffType,
          role: s.role,
          department: s.department ?? '',
          specialtiesText: s.specialties?.length ? s.specialties.join('\n') : '',
          email: s.email ?? '',
          phoneNumber: s.phoneNumber ?? '',
        });
        for (const e of s.schedule ?? []) {
          rows.push(this.scheduleEntryGroup(e));
        }
      } else {
        this.form.reset({
          firstName: '',
          lastName: '',
          staffType: StaffType.NonMedical,
          role: '',
          department: '',
          specialtiesText: '',
          email: '',
          phoneNumber: '',
        });
      }
    });
  }

  get scheduleRows(): FormArray<FormGroup> {
    return this.form.get('scheduleRows') as FormArray<FormGroup>;
  }

  private scheduleEntryGroup(e?: StaffScheduleEntryDto): FormGroup {
    return this.fb.group({
      dayOfWeek: [e?.dayOfWeek ?? 1, [Validators.required, Validators.min(0), Validators.max(6)]],
      startTime: [e ? trimTimeForInput(e.startTime) : '09:00', Validators.required],
      endTime: [e ? trimTimeForInput(e.endTime) : '17:00', Validators.required],
    });
  }

  addScheduleRow(): void {
    this.scheduleRows.push(this.scheduleEntryGroup());
  }

  removeScheduleRow(index: number): void {
    this.scheduleRows.removeAt(index);
  }

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const specialties = String(v.specialtiesText ?? '')
      .split(/\r?\n/)
      .map((s) => s.trim())
      .filter(Boolean);
    const schedule: StaffScheduleEntryDto[] = this.scheduleRows.controls.map((c) => {
      const g = c as FormGroup;
      return {
        dayOfWeek: Number(g.get('dayOfWeek')!.value),
        startTime: normalizeTimeForApi(String(g.get('startTime')!.value)),
        endTime: normalizeTimeForApi(String(g.get('endTime')!.value)),
      };
    });
    const body: StaffWriteRequest = {
      firstName: String(v.firstName ?? '').trim(),
      lastName: String(v.lastName ?? '').trim(),
      staffType: Number(v.staffType) as StaffType,
      role: String(v.role ?? '').trim(),
      department: v.department?.trim() ? v.department.trim() : null,
      specialties,
      schedule,
      email: v.email?.trim() ? v.email.trim() : null,
      phoneNumber: v.phoneNumber?.trim() ? v.phoneNumber.trim() : null,
    };
    this.save.emit(body);
  }

  cancel(): void {
    this.cancelled.emit();
  }
}
