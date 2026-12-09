import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Act, Api, createAct, listActs, listMembers, Membership } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import { FORM_FIELD_DEFAULTS } from '@healthy/shared/ui';

/** Durée d'un acte : multiple de 5 minutes entre 5 et 240 (RG-018, `staff.act_duration_invalid`). */
function durationValidator(control: AbstractControl): ValidationErrors | null {
  const value = Number(control.value);
  return Number.isInteger(value) && value >= 5 && value <= 240 && value % 5 === 0 ? null : { duration: true };
}

/** Actes et tarifs d'un établissement (US-011 critère 2) ; écran réservé à l'`establishment_admin` (garde de route, D16). */
@Component({
  selector: 'hy-acts',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatInputModule, TranslocoPipe],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './acts.component.html',
  styleUrl: './acts.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActsComponent {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly active = inject(ActiveEstablishmentService);

  protected readonly acts = signal<Act[]>([]);
  protected readonly members = signal<Membership[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);

  /** Praticiens actifs de l'établissement (RG-018 : un acte est rattaché à un praticien). */
  protected readonly practitioners = computed(() =>
    this.members().filter((m) => m.status === 'active' && !!m.professionalId && (m.roles ?? []).includes('practitioner')),
  );

  protected readonly form = this.fb.nonNullable.group({
    label: ['', [Validators.required, Validators.maxLength(200)]],
    professionalId: ['', Validators.required],
    durationMinutes: ['30', durationValidator],
    feeXof: ['', [Validators.required, Validators.min(0), Validators.pattern(/^\d+$/)]],
    depositXof: ['0', [Validators.min(0), Validators.pattern(/^\d+$/)]],
    cmuCovered: [false],
    onlineBooking: [false],
  });

  constructor() {
    effect(() => {
      const id = this.active.establishmentId();
      untracked(() => void this.reload(id));
    });
  }

  protected async create(): Promise<void> {
    const id = this.active.establishmentId();
    this.submitted.set(true);
    if (!id || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const raw = this.form.getRawValue();
    await this.run(async () => {
      await this.api.invoke(createAct, {
        'X-Establishment-Id': id,
        'Idempotency-Key': crypto.randomUUID(),
        body: {
          label: raw.label.trim(),
          professionalId: raw.professionalId,
          durationMinutes: Number(raw.durationMinutes),
          feeXof: Number(raw.feeXof),
          depositXof: Number(raw.depositXof),
          cmuCovered: raw.cmuCovered,
          onlineBooking: raw.onlineBooking,
        },
      });
      this.form.reset();
      this.submitted.set(false);
      this.acts.set(await this.api.invoke(listActs, { 'X-Establishment-Id': id }));
    });
  }

  private async reload(id: string | null): Promise<void> {
    if (id === null) {
      this.acts.set([]);
      this.members.set([]);
      return;
    }
    await this.run(async () => {
      const [acts, members] = await Promise.all([
        this.api.invoke(listActs, { 'X-Establishment-Id': id }),
        this.api.invoke(listMembers, { 'X-Establishment-Id': id }),
      ]);
      this.acts.set(acts);
      this.members.set(members);
    });
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await action();
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.busy.set(false);
    }
  }
}
