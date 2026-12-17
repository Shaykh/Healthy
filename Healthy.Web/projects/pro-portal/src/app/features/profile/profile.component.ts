import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, InjectionToken, Injector, OnInit, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import {
  Api,
  getMyProfessionalProfile,
  listReferentials,
  listVerificationDocuments,
  ProfessionalProfile,
  ProfessionalProfileInput,
  ReferentialItem,
  submitProfessionalForVerification,
  updateMyProfessionalProfile,
  uploadVerificationDocument,
} from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { TokenRefreshService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  InfoItem,
  InfoListComponent,
  NoticeComponent,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';

import { checkDocumentFile } from '../../core/document-file';
import { focusAfterRender } from '../../core/focus';
import { isNonClinicalOnly } from '../../core/non-clinical';
import { orEmpty } from '../../core/text';
import { ActionFeedback } from '../../core/action-feedback';

/** Types de justificatif d'un professionnel (contrat `DocumentUpload.kind`, RG-010). */
type ProfessionalDocumentKind = 'diploma' | 'order_registration' | 'practice_authorisation' | 'identity';

/**
 * Attente de la projection des justificatifs dans Staff : Compliance publie `compliance.verification-document-added` par son
 * outbox (intervalle de 5 s par défaut), Staff le projette ensuite. Une soumission refusée pour une pièce pourtant déposée
 * dans Compliance est relancée toutes les `intervalMs`, au plus `timeoutMs`.
 */
export const DOCUMENT_PROJECTION_WAIT = new InjectionToken<{ intervalMs: number; timeoutMs: number }>('DOCUMENT_PROJECTION_WAIT', {
  factory: () => ({ intervalMs: 1_000, timeoutMs: 20_000 }),
});

/** Longueurs maximales des champs texte du profil (alignées sur les validateurs de l'API Staff). */
export const PROFILE_MAX_LENGTHS = { name: 100, orderNumber: 50, bio: 1000 } as const;

/**
 * Profil professionnel (US-007, D16) : identité, profession, spécialités, numéro d'Ordre, justificatifs (type et taille vérifiés
 * avant l'envoi), soumission, statut de vérification et motif de refus. Le premier enregistrement crée le profil : le jeton est alors
 * rafraîchi jusqu'à l'apparition du claim `professional_id` (D7).
 */
@Component({
  selector: 'hy-profile',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    TranslocoPipe,
    EmptyStateComponent,
    InfoListComponent,
    NoticeComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly tokens = inject(TokenRefreshService);
  private readonly auth = inject(AuthService);
  private readonly projectionWait = inject(DOCUMENT_PROJECTION_WAIT);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly maxLengths = PROFILE_MAX_LENGTHS;
  protected readonly profile = signal<ProfessionalProfile | null>(null);
  /** Types des justificatifs déposés, lus dans Compliance (source du dépôt, à jour dès la réponse de l'envoi). */
  private readonly uploadedKinds = signal<ReadonlySet<string>>(new Set());
  protected readonly professions = signal<ReferentialItem[]>([]);
  protected readonly specialties = signal<ReferentialItem[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly saved = signal(false);
  protected readonly pending = signal(false);
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  /** Vrai une fois la lecture du profil terminée (trouvé ou non) : évite d'annoncer « aucun profil » pendant le chargement. */
  protected readonly loaded = signal(false);
  /** Formulaire du profil affiché à la demande (« Modifier mon profil » / « Créer mon profil »), à la place de la lecture. */
  protected readonly formOpen = signal(false);
  /** Type de la profession choisie, relu à chaque changement du formulaire (le numéro d'Ordre en dépend). */
  private readonly selectedProfession = signal('');

  /** Vrai si la profession choisie exige un numéro d'inscription à l'Ordre (RG-010, référentiel `professions`). */
  protected readonly orderRequired = computed(
    () => this.professions().find((p) => p.code === this.selectedProfession())?.requiresOrderRegistration === true,
  );

  protected readonly form = this.fb.nonNullable.group(
    {
      firstName: ['', [Validators.required, Validators.maxLength(PROFILE_MAX_LENGTHS.name)]],
      lastName: ['', [Validators.required, Validators.maxLength(PROFILE_MAX_LENGTHS.name)]],
      profession: ['', Validators.required],
      specialtyCodes: [[] as string[]],
      orderNumber: ['', Validators.maxLength(PROFILE_MAX_LENGTHS.orderNumber)],
      gender: [''],
      bio: ['', Validators.maxLength(PROFILE_MAX_LENGTHS.bio)],
    },
    { validators: (group: AbstractControl) => this.orderNumberRequired(group) },
  );

  /** Vrai pour un compte dont toutes les appartenances sont non soignantes (secrétaire, accueil, facturation), RCT-12-17. */
  private readonly nonClinicalOnly = computed(() => this.auth.isKeycloakEnabled() && isNonClinicalOnly(this.auth.establishments()));

  /**
   * Vrai si seul l'encadré d'information est affiché : compte non soignant sans profil, ou dont le profil n'a pas de profession
   * (profil minimal créé à l'acceptation d'une invitation). La profession étant obligatoire à l'enregistrement, un formulaire
   * ne pourrait jamais aboutir (RCT-12-17, RCT-12-19).
   */
  protected readonly noticeOnly = computed(() => this.nonClinicalOnly() && !this.profile()?.profession);

  /** Statut de vérification courant (`draft` tant qu'aucun profil n'existe). */
  protected readonly status = computed(() => this.profile()?.verificationStatus ?? 'draft');
  protected readonly canSubmit = computed(() => this.profile() !== null && ['draft', 'rejected'].includes(this.status()));
  protected readonly documentKinds = computed<ProfessionalDocumentKind[]>(() =>
    // RG-010 : inscription à l'Ordre pour une profession à Ordre, autorisation d'exercer sinon.
    this.orderRequired() ? ['diploma', 'order_registration', 'identity'] : ['diploma', 'practice_authorisation', 'identity'],
  );

  async ngOnInit(): Promise<void> {
    this.form.controls.profession.valueChanges.subscribe((value) => this.selectedProfession.set(value));
    try {
      const [professions, specialties] = await Promise.all([
        this.api.invoke(listReferentials, { kind: 'professions' }),
        this.api.invoke(listReferentials, { kind: 'specialties' }),
      ]);
      this.professions.set(professions);
      this.specialties.set(specialties);
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    }
    await this.load();
  }

  /** Libellé d'une entrée de référentiel (profession, spécialité) ; le code s'il est inconnu. */
  protected label(items: ReferentialItem[], code: string | undefined): string {
    return items.find((item) => item.code === code)?.label ?? orEmpty(code);
  }

  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  protected readonly severity = statusSeverity;

  /** Informations du profil en lecture ; une valeur absente est remplacée par « Non renseigné » par la liste. */
  protected summaryItems(current: ProfessionalProfile): InfoItem[] {
    const t = (key: string): string => this.transloco.translate(key);
    const items: InfoItem[] = [
      { label: `${t('profile.fields.firstName')} / ${t('profile.fields.lastName')}`, value: `${orEmpty(current.firstName)} ${orEmpty(current.lastName)}`.trim() },
      { label: t('profile.fields.gender'), value: current.gender ? t(`profile.gender.${current.gender}`) : null },
      { label: t('profile.fields.profession'), value: this.label(this.professions(), current.profession) },
      { label: t('profile.fields.specialties'), value: this.specialtyLabels(current.specialtyCodes) },
    ];
    if (this.orderRequired()) {
      items.push({ label: t('profile.fields.orderNumber'), value: current.orderNumber });
    }
    items.push({ label: t('profile.fields.bio'), value: current.bio });
    return items;
  }

  /** Spécialités du profil lues sous forme de libellés, séparés par une virgule. */
  protected specialtyLabels(codes: string[] | undefined): string {
    return (codes ?? []).map((code) => this.label(this.specialties(), code)).join(', ');
  }

  /**
   * Ouvre le formulaire du profil (pré-rempli pour une modification, vide pour la création) et y place le focus. Un prénom ou
   * un nom vide est rempli avec ceux du jeton, saisis à l'inscription (RCT-12-18) ; une valeur enregistrée n'est jamais écrasée.
   */
  protected openForm(): void {
    this.saved.set(false);
    const { firstName, lastName } = this.form.controls;
    if (firstName.value.trim() === '') {
      firstName.setValue(this.auth.givenName() ?? '');
    }
    if (lastName.value.trim() === '') {
      lastName.setValue(this.auth.familyName() ?? '');
    }
    this.formOpen.set(true);
    focusAfterRender(this.injector, this.host, '.profile__form input');
  }

  /** Referme le formulaire, abandonne la saisie (valeurs courantes rétablies) et rend le focus au bouton d'ouverture. */
  protected closeForm(): void {
    const current = this.profile();
    if (current === null) {
      this.form.reset();
    } else {
      this.apply(current);
    }
    this.submitted.set(false);
    this.formOpen.set(false);
    focusAfterRender(this.injector, this.host, '.profile__open-form');
  }

  /** Vrai si la pièce est déposée : dans Compliance, ou déjà projetée dans le profil par Staff. */
  protected hasDocument(kind: string): boolean {
    return this.uploadedKinds().has(kind) || (this.profile()?.documents ?? []).some((d) => d.kind === kind);
  }

  protected async save(): Promise<void> {
    this.submitted.set(true);
    this.saved.set(false);
    this.pending.set(false);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const raw = this.form.getRawValue();
    const body: ProfessionalProfileInput = {
      firstName: raw.firstName.trim(),
      lastName: raw.lastName.trim(),
      profession: raw.profession,
      specialtyCodes: raw.specialtyCodes,
      orderNumber: raw.orderNumber.trim() || undefined,
      gender: raw.gender === 'female' || raw.gender === 'male' ? raw.gender : undefined,
      bio: raw.bio.trim() || undefined,
    };
    const firstSave = this.profile() === null;
    await this.run(async () => {
      this.apply(await this.api.invoke(updateMyProfessionalProfile, { body }));
      this.formOpen.set(false);
      this.saved.set(true);
      this.feedback.success('profile.saved');
      if (firstSave) {
        // Le claim `professional_id` est posé par Staff de façon asynchrone (D7) : attente bornée, message explicite au-delà.
        const ready = await this.tokens.refreshUntil((auth) => auth.professionalId() !== null);
        this.pending.set(!ready);
      }
    });
  }

  protected async submit(): Promise<void> {
    await this.run(async () => {
      const deadline = Date.now() + this.projectionWait.timeoutMs;
      for (;;) {
        try {
          this.apply(await this.api.invoke(submitProfessionalForVerification));
          this.feedback.success('profile.submittedNotice');
          return;
        } catch (err) {
          // Pièce refusée mais déjà déposée dans Compliance : la projection de Staff n'a pas encore suivi, nouvelle tentative.
          if (Date.now() >= deadline || !(await this.awaitingProjection(err))) {
            throw err;
          }
          await new Promise<void>((resolve) => setTimeout(resolve, this.projectionWait.intervalMs));
        }
      }
    });
  }

  /** Vrai si `err` est un `staff.missing_document` dont toutes les pièces sont déjà déposées dans Compliance (relues). */
  private async awaitingProjection(err: unknown): Promise<boolean> {
    if (!(err instanceof HttpErrorResponse)) {
      return false;
    }
    const body = err.error as { code?: unknown; missingDocuments?: unknown } | null;
    if (body?.code !== 'staff.missing_document' || !Array.isArray(body.missingDocuments) || body.missingDocuments.length === 0) {
      return false;
    }
    await this.reloadDocuments();
    const uploaded = this.uploadedKinds();
    return body.missingDocuments.every((kind) => typeof kind === 'string' && uploaded.has(kind));
  }

  protected async onFile(kind: ProfessionalDocumentKind, event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    const subjectId = this.profile()?.id as string;
    if (!file) {
      return;
    }
    const problem = checkDocumentFile(file);
    if (problem !== null) {
      const message = this.transloco.translate(problem === 'type' ? 'profile.documents.errors.type' : 'profile.documents.errors.size');
      this.error.set(message);
      this.feedback.error(message);
      input.value = '';
      return;
    }
    await this.run(async () => {
      await this.api.invoke(uploadVerificationDocument, {
        'Idempotency-Key': crypto.randomUUID(),
        body: { file, kind, subjectId },
      });
      // « Déposé » se lit dans Compliance : la projection de Staff suit de façon asynchrone (outbox).
      await this.reloadDocuments();
      this.feedback.success('profile.documents.uploaded');
    });
    input.value = '';
  }

  private async load(): Promise<void> {
    try {
      await this.reloadProfile();
      await this.reloadDocuments();
    } catch (err) {
      // Aucun profil encore : le formulaire reste vide (le premier enregistrement le crée).
      if (!(err instanceof HttpErrorResponse && err.status === 404)) {
        this.error.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      this.loaded.set(true);
    }
  }

  private async reloadProfile(): Promise<void> {
    this.apply(await this.api.invoke(getMyProfessionalProfile));
  }

  /** Relit dans Compliance les justificatifs déposés pour le profil (aucun avant la création du profil). */
  private async reloadDocuments(): Promise<void> {
    const subjectId = this.profile()?.id;
    if (!subjectId) {
      return;
    }
    const documents = await this.api.invoke(listVerificationDocuments, { subjectId });
    this.uploadedKinds.set(new Set(documents.flatMap((d) => (d.kind ? [d.kind] : []))));
  }

  private apply(profile: ProfessionalProfile): void {
    this.profile.set(profile);
    this.selectedProfession.set(orEmpty(profile.profession));
    this.form.reset(
      {
        firstName: orEmpty(profile.firstName),
        lastName: orEmpty(profile.lastName),
        profession: orEmpty(profile.profession),
        specialtyCodes: profile.specialtyCodes ?? [],
        orderNumber: orEmpty(profile.orderNumber),
        gender: orEmpty(profile.gender),
        bio: orEmpty(profile.bio),
      },
      { emitEvent: false },
    );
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

  private orderNumberRequired(group: AbstractControl): ValidationErrors | null {
    const order = (group.value as { orderNumber: string }).orderNumber.trim();
    return this.orderRequired() && order === '' ? { orderNumberRequired: true } : null;
  }
}
