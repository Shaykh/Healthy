import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, ConsentRequirement, getConsentRequirements, grantConsent } from '@healthy/shared/api';
import { NoticeComponent, PageHeaderComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../core/action-feedback';
import { ActionRunner, ActionState } from '../../core/action-runner';
import { PatientSession } from '../../core/patient-session';
import { RETURN_URL_KEY } from '../../core/registration.guard';

/** Texte en vigueur d'un consentement d'inscription, tel qu'affiché. */
interface RequirementView {
  kind: NonNullable<ConsentRequirement['kind']>;
  version: string;
  text: string;
  required: boolean;
}

/**
 * Seconde étape de la fin d'inscription (RG-009, D4) : les textes en vigueur (`getConsentRequirements`, anonyme) sont affichés,
 * le patient accepte chacun, puis `grantConsent` est appelé pour la version affichée. Sans les consentements obligatoires,
 * aucun appel n'est fait et un message le dit (le patient ne peut que rechercher).
 */
@Component({
  selector: 'hy-onboarding-consents',
  imports: [MatButtonModule, TranslocoPipe, NoticeComponent, PageHeaderComponent],
  templateUrl: './onboarding-consents.component.html',
  styleUrl: './onboarding.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OnboardingConsentsComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly transloco = inject(TranslocoService);
  private readonly runner = inject(ActionRunner);
  private readonly feedback = inject(ActionFeedback);
  private readonly session = inject(PatientSession);

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly state: ActionState = { busy: this.busy, error: this.error };
  protected readonly requirements = signal<RequirementView[]>([]);
  /** Types de consentement cochés par le patient. */
  protected readonly accepted = signal<ReadonlySet<string>>(new Set());

  async ngOnInit(): Promise<void> {
    await this.runner.run(this.state, async () => {
      const { items } = await this.api.invoke(getConsentRequirements);
      this.requirements.set((items as Required<ConsentRequirement>[]).map(({ kind, version, text, required }) => ({ kind, version, text, required })));
    });
  }

  protected toggle(kind: string, checked: boolean): void {
    const next = new Set(this.accepted());
    if (checked) {
      next.add(kind);
    } else {
      next.delete(kind);
    }
    this.accepted.set(next);
  }

  protected async submit(): Promise<void> {
    const missing = this.requirements().some((item) => item.required && !this.accepted().has(item.kind));
    if (missing) {
      this.runner.fail(this.state, this.transloco.translate('onboarding.consents.mustAccept'));
      return;
    }
    await this.runner.run(this.state, async () => {
      for (const item of this.requirements().filter((r) => this.accepted().has(r.kind))) {
        await this.api.invoke(grantConsent, {
          'Idempotency-Key': crypto.randomUUID(),
          body: { kind: item.kind, version: item.version },
        });
      }
      await this.session.refresh();
      this.feedback.success('onboarding.consents.saved');
      const back = sessionStorage.getItem(RETURN_URL_KEY);
      sessionStorage.removeItem(RETURN_URL_KEY);
      await this.router.navigateByUrl(back ?? '/');
    });
  }
}
