import { ChangeDetectionStrategy, Component, ElementRef, inject, Injector, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { addDependent, addDependentGuardian, Api, DependentInput, listMyDependents, PatientProfile, removeDependent, updateDependent } from '@healthy/shared/api';
import { ConfirmService, EmptyStateComponent, FORM_FIELD_DEFAULTS, NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../core/action-feedback';
import { ActionRunner, ActionState } from '../../core/action-runner';
import { BookingPeople } from '../../core/booking-people';
import { focusAfterRender } from '../../core/focus';
import { orEmpty } from '../../core/text';

/** Relations proposées pour un proche (le contrat laisse la relation libre ; libellés `dependents.relationships.*`). */
export const RELATIONSHIPS = ['child', 'parent', 'spouse', 'other'] as const;
const NAME_MAX_LENGTH = 100;
/** Nombre maximal de responsables d'un proche (RG-004). */
const MAX_GUARDIANS = 2;

/**
 * Proches (US-004, RG-004) : liste avec la relation et le rôle (représentant légal ou aidant), ajout, modification et ajout d'un
 * second responsable (réservés au représentant légal), retrait de son propre lien (refusé s'il laisse un mineur sans
 * représentant légal). Formulaires affichés à la demande ; les refus (`patient.last_legal_representative`,
 * `patient.guardian_limit_reached`) sont traduits. Le second responsable est désigné par le numéro de son compte : la réponse
 * à un numéro inconnu est celle d'un refus quelconque (D3). EVO-13-001 : le bouton du second responsable est désactivé, avec
 * son explication visible, quand le proche a déjà deux responsables ; un détail dépliable montre l'identité, la relation, le
 * rôle de l'appelant et les responsables (« Vous » pour l'appelant).
 */
@Component({
  selector: 'hy-dependents',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, TranslocoPipe, EmptyStateComponent, NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './dependents.component.html',
  styleUrl: './dependents.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DependentsComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly runner = inject(ActionRunner);
  private readonly feedback = inject(ActionFeedback);
  private readonly confirm = inject(ConfirmService);
  private readonly injector = inject(Injector);
  private readonly bookingPeople = inject(BookingPeople);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly relationships = RELATIONSHIPS;
  protected readonly maxLength = NAME_MAX_LENGTH;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly state: ActionState = { busy: this.busy, error: this.error };
  protected readonly dependents = signal<PatientProfile[]>([]);
  protected readonly loaded = signal(false);
  /** Formulaire d'ajout ou de modification ouvert (à la demande). */
  protected readonly formOpen = signal(false);
  /** Identifiant du proche modifié, `null` pour un ajout. */
  protected readonly editingId = signal<string | null>(null);
  /** Identifiant du proche dont on ajoute le second responsable (formulaire ouvert), sinon `null`. */
  protected readonly guardianId = signal<string | null>(null);
  /** Identifiant du proche dont le détail est déplié, sinon `null`. */
  protected readonly detailId = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    lastName: ['', [Validators.required, Validators.maxLength(NAME_MAX_LENGTH)]],
    firstName: ['', [Validators.required, Validators.maxLength(NAME_MAX_LENGTH)]],
    dateOfBirth: ['', Validators.required],
    gender: [''],
    relationship: ['child', Validators.required],
    legalRepresentative: [true],
  });

  protected readonly guardianForm = this.fb.nonNullable.group({
    phone: ['', [Validators.required, Validators.pattern(/^\+[1-9]\d{6,14}$/)]],
    legalRepresentative: ['true'],
  });

  async ngOnInit(): Promise<void> {
    await this.reload();
    this.openRequested();
  }

  /** Vrai quand le proche a déjà deux responsables (RG-004) : l'ajout d'un second responsable est alors inutile. */
  protected guardianLimitReached(dependent: PatientProfile): boolean {
    return (dependent.guardians?.length ?? 0) >= MAX_GUARDIANS;
  }

  /** Ouvre ou referme le détail du proche (région dépliée sous la ligne, `aria-expanded` sur le bouton). */
  protected toggleDetail(dependent: PatientProfile): void {
    this.detailId.set(this.detailId() === dependent.id ? null : (dependent.id as string));
  }

  /** Referme le détail et rend le focus au bouton qui l'a ouvert. */
  protected closeDetail(dependent: PatientProfile): void {
    this.detailId.set(null);
    focusAfterRender(this.injector, this.host, `[aria-controls="dependents-detail-${dependent.id}"]`);
  }

  protected openAdd(): void {
    this.guardianId.set(null);
    this.editingId.set(null);
    this.form.reset({ lastName: '', firstName: '', dateOfBirth: '', gender: '', relationship: 'child', legalRepresentative: true });
    this.openForm();
  }

  protected openEdit(dependent: PatientProfile): void {
    this.guardianId.set(null);
    this.editingId.set(dependent.id as string);
    this.form.reset({
      lastName: orEmpty(dependent.lastName),
      firstName: orEmpty(dependent.firstName),
      dateOfBirth: orEmpty(dependent.dateOfBirth),
      gender: orEmpty(dependent.gender),
      relationship: orEmpty(dependent.relationship),
      legalRepresentative: dependent.legalRepresentative === true,
    });
    this.openForm();
  }

  protected closeForm(): void {
    this.formOpen.set(false);
    focusAfterRender(this.injector, this.host, '.dependents__open-add');
  }

  protected openGuardian(dependent: PatientProfile): void {
    this.formOpen.set(false);
    this.guardianForm.reset({ phone: '', legalRepresentative: 'true' });
    this.error.set(null);
    this.guardianId.set(dependent.id as string);
    focusAfterRender(this.injector, this.host, '.dependents__guardian-form input');
  }

  protected closeGuardian(): void {
    this.guardianId.set(null);
  }

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const raw = this.form.getRawValue();
    const body: DependentInput = {
      firstName: raw.firstName.trim(),
      lastName: raw.lastName.trim(),
      dateOfBirth: raw.dateOfBirth,
      gender: raw.gender || undefined,
      relationship: raw.relationship,
      legalRepresentative: raw.legalRepresentative,
    };
    const dependentId = this.editingId();
    const saved = await this.runner.run(this.state, async () => {
      if (dependentId === null) {
        await this.api.invoke(addDependent, { 'Idempotency-Key': crypto.randomUUID(), body });
      } else {
        await this.api.invoke(updateDependent, { dependentId, body });
      }
      await this.load();
    });
    if (saved) {
      this.formOpen.set(false);
      this.feedback.success(dependentId === null ? 'dependents.added' : 'dependents.updated');
      focusAfterRender(this.injector, this.host, '.dependents__open-add');
    }
  }

  protected async addGuardian(): Promise<void> {
    if (this.guardianForm.invalid) {
      this.guardianForm.markAllAsTouched();
      return;
    }
    const raw = this.guardianForm.getRawValue();
    const dependentId = this.guardianId() as string;
    const saved = await this.runner.run(this.state, async () => {
      await this.api.invoke(addDependentGuardian, {
        dependentId,
        'Idempotency-Key': crypto.randomUUID(),
        body: { phone: raw.phone, legalRepresentative: raw.legalRepresentative === 'true' },
      });
      await this.load();
    });
    if (saved) {
      this.guardianId.set(null);
      this.feedback.success('dependents.guardianAdded');
    }
  }

  /** Retire le lien du patient avec le proche, après confirmation (la personne n'est pas supprimée). */
  protected remove(dependent: PatientProfile): void {
    this.confirm.confirm({
      header: this.transloco.translate('dependents.removeConfirmTitle'),
      message: this.transloco.translate('dependents.removeConfirmMessage', { name: `${orEmpty(dependent.firstName)} ${orEmpty(dependent.lastName)}`.trim() }),
      icon: 'warning',
      danger: true,
      accept: () => {
        void this.runner
          .run(this.state, async () => {
            await this.api.invoke(removeDependent, { dependentId: dependent.id as string });
            await this.load();
          })
          .then((removed) => removed && this.feedback.success('dependents.removed'));
      },
    });
  }

  /**
   * Arrivée depuis une réservation refusée pour profil incomplet : le représentant légal obtient la fiche du proche à modifier,
   * un aidant son détail en lecture.
   */
  private openRequested(): void {
    const id = this.bookingPeople.focusDependentId;
    this.bookingPeople.focusDependentId = null;
    const dependent = this.dependents().find((d) => d.id === id);
    if (!dependent) {
      return;
    }
    if (dependent.legalRepresentative) {
      this.openEdit(dependent);
    } else {
      this.detailId.set(dependent.id as string);
      focusAfterRender(this.injector, this.host, '.dependents__detail-close');
    }
  }

  private openForm(): void {
    this.error.set(null);
    this.formOpen.set(true);
    focusAfterRender(this.injector, this.host, '.dependents__form input');
  }

  private async reload(): Promise<void> {
    await this.runner.run(this.state, () => this.load());
    this.loaded.set(true);
  }

  private async load(): Promise<void> {
    this.dependents.set(await this.api.invoke(listMyDependents));
  }
}
