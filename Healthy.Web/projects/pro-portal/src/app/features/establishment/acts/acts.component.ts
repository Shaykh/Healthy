import { ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatTableModule } from '@angular/material/table';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Act, Api, createAct, listActs, listMembers, Membership } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import {
  ActiveEstablishmentService,
  ESTABLISHMENT_ADMIN_ROLE,
  ESTABLISHMENT_PRACTITIONER_ROLE,
  hasEstablishmentRole,
} from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import { EmptyStateComponent, FORM_FIELD_DEFAULTS, NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent, XofPipe } from '@healthy/shared/ui';
import { ActionFeedback } from '../../../core/action-feedback';
import { focusAfterRender } from '../../../core/focus';

/** Durée d'un acte : multiple de 5 minutes entre 5 et 240 (RG-018, `staff.act_duration_invalid`). */
function durationValidator(control: AbstractControl): ValidationErrors | null {
  const value = Number(control.value);
  return Number.isInteger(value) && value >= 5 && value <= 240 && value % 5 === 0 ? null : { duration: true };
}

/**
 * Actes et tarifs d'un établissement (US-011 critère 2) ; écran de l'`establishment_admin` (tous les actes) et du `practitioner` (ses actes,
 * POL-141 `own-agenda`, REV-12-002) : la garde de route est `establishmentRoleGuard`. Le praticien non administrateur ne charge pas les membres
 * (POL-111 réservé à l'administrateur) et crée ses actes avec le `professionalId` de son jeton.
 */
@Component({
  selector: 'hy-acts',
  imports: [
    XofPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatTableModule,
    TranslocoPipe,
    EmptyStateComponent,
    NoticeComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './acts.component.html',
  styleUrl: './acts.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActsComponent {
  protected readonly columns = ['label', 'duration', 'fee', 'cmu'];
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly active = inject(ActiveEstablishmentService);
  private readonly auth = inject(AuthService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly acts = signal<Act[]>([]);
  protected readonly members = signal<Membership[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  /** Formulaire d'ajout affiché à la demande (bouton « Ajouter un acte »), sous la liste des actes. */
  protected readonly formOpen = signal(false);

  /** Praticien sans être administrateur de l'établissement actif (avec Keycloak) : mode « mes actes ». */
  protected readonly practitionerOnly = computed(() => {
    if (!this.auth.isKeycloakEnabled()) {
      return false;
    }
    const memberships = this.auth.establishments();
    const id = this.active.establishmentId();
    return hasEstablishmentRole(memberships, id, [ESTABLISHMENT_PRACTITIONER_ROLE]) && !hasEstablishmentRole(memberships, id, [ESTABLISHMENT_ADMIN_ROLE]);
  });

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

  protected openForm(): void {
    this.formOpen.set(true);
    focusAfterRender(this.injector, this.host, '.acts__form input');
  }

  /** Referme le formulaire, efface la saisie (valeurs par défaut rétablies) et rend le focus au bouton d'ouverture. */
  protected closeForm(): void {
    this.resetForm();
    focusAfterRender(this.injector, this.host, '.acts__open-form');
  }

  protected async create(): Promise<void> {
    const id = this.active.establishmentId();
    this.submitted.set(true);
    if (this.practitionerOnly()) {
      // Le champ « praticien » n'est pas affiché : l'identifiant vient du jeton.
      const professionalId = this.auth.professionalId() ?? '';
      this.form.controls.professionalId.setValue(professionalId);
      // REV-12-006 : sans identifiant au jeton, le message va dans la zone d'erreur visible.
      this.error.set(professionalId ? null : this.transloco.translate('acts.errors.noProfessionalId'));
      if (!professionalId) {
        this.feedback.error(this.transloco.translate('acts.errors.noProfessionalId'));
      }
    }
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
      this.feedback.success('acts.created');
      this.resetForm();
      this.acts.set(await this.api.invoke(listActs, { 'X-Establishment-Id': id }));
    });
  }

  private resetForm(): void {
    this.form.reset();
    this.submitted.set(false);
    this.formOpen.set(false);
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
        this.practitionerOnly() ? Promise.resolve<Membership[]>([]) : this.api.invoke(listMembers, { 'X-Establishment-Id': id }),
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
      // Message en haut de l'écran et notification flottante, visible même en bas d'une page longue.
      const message = httpErrorDetail(err, this.transloco);
      this.error.set(message);
      this.feedback.error(message);
    } finally {
      this.busy.set(false);
    }
  }
}
