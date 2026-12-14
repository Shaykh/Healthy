import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, Injector, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, Coverage, PatientProfile, updateMyPatientProfile } from '@healthy/shared/api';
import { ConfirmService, EmptyStateComponent, FORM_FIELD_DEFAULTS, NoticeComponent, SectionCardComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../core/action-feedback';
import { ActionRunner, ActionState } from '../../core/action-runner';
import { focusAfterRender } from '../../core/focus';
import { PatientSession } from '../../core/patient-session';
import { toProfileInput } from '../../core/patient-input';

/** Longueurs maximales de la couverture (alignées sur les validateurs de l'API Patient). */
export const COVERAGE_MAX_LENGTHS = { number: 50, insurer: 50 } as const;

/** L'assureur est obligatoire pour une assurance (pas pour la CMU). */
function insurerRequired(group: AbstractControl): ValidationErrors | null {
  const { kind, insurerCode } = group.value as { kind: string; insurerCode: string };
  return kind === 'insurance' && insurerCode.trim() === '' ? { insurerRequired: true } : null;
}

/**
 * Couverture du patient (US-003 c2, RG-006) : CMU ou assurance (assureur, échéance), toujours déclarative, donc affichée avec
 * la mention « non vérifiée » (`verified = false`). Les couvertures sont écrites avec le profil (`updateMyPatientProfile`).
 */
@Component({
  selector: 'hy-coverage',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, TranslocoPipe, EmptyStateComponent, NoticeComponent, SectionCardComponent, StatusBadgeComponent],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './coverage.component.html',
  styleUrl: './coverage.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CoverageComponent {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly runner = inject(ActionRunner);
  private readonly feedback = inject(ActionFeedback);
  private readonly confirm = inject(ConfirmService);
  private readonly session = inject(PatientSession);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly maxLengths = COVERAGE_MAX_LENGTHS;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly state: ActionState = { busy: this.busy, error: this.error };
  protected readonly formOpen = signal(false);
  protected readonly coverages = computed(() => (this.session.profile() as PatientProfile).coverages ?? []);

  protected readonly form = this.fb.nonNullable.group(
    {
      kind: ['cmu'],
      number: ['', [Validators.required, Validators.maxLength(COVERAGE_MAX_LENGTHS.number)]],
      insurerCode: ['', Validators.maxLength(COVERAGE_MAX_LENGTHS.insurer)],
      validTo: [''],
    },
    { validators: insurerRequired },
  );

  /** Ouvre le formulaire d'ajout (vide) et y place le focus. */
  protected openForm(): void {
    this.form.reset({ kind: 'cmu', number: '', insurerCode: '', validTo: '' });
    this.error.set(null);
    this.formOpen.set(true);
    focusAfterRender(this.injector, this.host, '.coverage__form select');
  }

  protected closeForm(): void {
    this.formOpen.set(false);
    focusAfterRender(this.injector, this.host, '.coverage__open-form');
  }

  protected async add(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const raw = this.form.getRawValue();
    const created: Coverage = {
      kind: raw.kind as Coverage['kind'],
      number: raw.number.trim(),
      insurerCode: raw.kind === 'insurance' ? raw.insurerCode.trim() : undefined,
      validTo: raw.validTo || undefined,
    };
    if (await this.save([...this.coverages(), created])) {
      this.formOpen.set(false);
      this.feedback.success('coverage.added');
      focusAfterRender(this.injector, this.host, '.coverage__open-form');
    }
  }

  /** Retire une couverture après confirmation. */
  protected remove(index: number): void {
    this.confirm.confirm({
      header: this.transloco.translate('coverage.removeConfirmTitle'),
      message: this.transloco.translate('coverage.removeConfirmMessage'),
      icon: 'warning',
      danger: true,
      accept: () => {
        void this.save(this.coverages().filter((_, i) => i !== index)).then((saved) => saved && this.feedback.success('coverage.removed'));
      },
    });
  }

  private save(coverages: Coverage[]): Promise<boolean> {
    return this.runner.run(this.state, async () => {
      const profile = this.session.profile() as PatientProfile;
      this.session.setProfile(await this.api.invoke(updateMyPatientProfile, { body: toProfileInput(profile, { coverages }) }));
    });
  }
}
