import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, updateMyPatientProfile } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { TokenRefreshService } from '@healthy/shared/establishment';
import { FORM_FIELD_DEFAULTS, NoticeComponent, PageHeaderComponent, SectionCardComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../core/action-feedback';
import { ActionRunner, ActionState } from '../../core/action-runner';
import { isAdult } from '../../core/age';
import { PatientSession } from '../../core/patient-session';

/** Longueur maximale des noms et prénoms (alignée sur les validateurs de l'API Patient). */
export const NAME_MAX_LENGTH = 100;

/**
 * Première étape de la fin d'inscription (US-001 c4, D6) : identité du patient. Le téléphone est celui du compte (affiché,
 * jamais envoyé). Une personne de moins de 18 ans est refusée avec l'invitation à se faire ajouter comme proche
 * (`patient.underage`). Le premier enregistrement crée le profil : le jeton est alors rafraîchi jusqu'à l'apparition du claim
 * `patient_id` (attente bornée à 30 s, D6), puis le patient passe aux consentements.
 */
@Component({
  selector: 'hy-onboarding-profile',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, TranslocoPipe, NoticeComponent, PageHeaderComponent, SectionCardComponent],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './onboarding-profile.component.html',
  styleUrl: './onboarding.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OnboardingProfileComponent {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly transloco = inject(TranslocoService);
  private readonly runner = inject(ActionRunner);
  private readonly feedback = inject(ActionFeedback);
  private readonly tokens = inject(TokenRefreshService);
  private readonly session = inject(PatientSession);
  protected readonly auth = inject(AuthService);

  protected readonly maxLength = NAME_MAX_LENGTH;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Vrai quand le claim `patient_id` n'est pas apparu dans le délai : « création en cours », avec un bouton pour continuer. */
  protected readonly pending = signal(false);
  private readonly state: ActionState = { busy: this.busy, error: this.error };

  protected readonly form = this.fb.nonNullable.group({
    lastName: ['', [Validators.required, Validators.maxLength(NAME_MAX_LENGTH)]],
    firstName: ['', [Validators.required, Validators.maxLength(NAME_MAX_LENGTH)]],
    dateOfBirth: ['', Validators.required],
    gender: [''],
  });

  protected async save(): Promise<void> {
    this.pending.set(false);
    this.error.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const raw = this.form.getRawValue();
    if (!isAdult(raw.dateOfBirth)) {
      this.runner.fail(this.state, this.transloco.translate('errors.patient.underage'));
      return;
    }
    const body = { firstName: raw.firstName.trim(), lastName: raw.lastName.trim(), dateOfBirth: raw.dateOfBirth, gender: raw.gender || undefined };
    await this.runner.run(this.state, async () => {
      this.session.setProfile(await this.api.invoke(updateMyPatientProfile, { body }));
      this.feedback.success('onboarding.profile.saved');
      await this.proceed();
    });
  }

  /** Reprend l'attente du claim (bouton « Continuer » du message « création en cours »). */
  protected async resume(): Promise<void> {
    await this.runner.run(this.state, () => this.proceed());
  }

  private async proceed(): Promise<void> {
    const ready = await this.tokens.refreshUntil((auth) => auth.patientId() !== null);
    this.pending.set(!ready);
    if (ready) {
      await this.router.navigateByUrl('/onboarding/consents');
    }
  }
}
