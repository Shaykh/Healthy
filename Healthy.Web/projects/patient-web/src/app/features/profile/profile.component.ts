import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, Injector, OnInit, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, listReferentials, PatientProfile, ReferentialItem, updateMyPatientProfile } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { FORM_FIELD_DEFAULTS, InfoItem, InfoListComponent, NoticeComponent, PageHeaderComponent, SectionCardComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../core/action-feedback';
import { ActionRunner, ActionState } from '../../core/action-runner';
import { isAdult } from '../../core/age';
import { focusAfterRender } from '../../core/focus';
import { PatientSession } from '../../core/patient-session';
import { toProfileInput } from '../../core/patient-input';
import { orEmpty } from '../../core/text';
import { CoverageComponent } from './coverage.component';

/** Longueurs maximales des champs texte du profil (alignées sur les validateurs de l'API Patient). */
export const PROFILE_MAX_LENGTHS = { name: 100, address: 300, email: 254, phone: 20 } as const;

/** Refuse une date de naissance de moins de 18 ans (RG-003) ; l'absence de valeur est signalée par `required`. */
function adultValidator(control: AbstractControl<string>): ValidationErrors | null {
  return isAdult(control.value) ? null : { underage: true };
}

/**
 * Profil du patient (US-003) : identité, adresse, commune du référentiel de Directory, contact d'urgence ; bandeau « profil
 * incomplet » listant les champs manquants (`missingFields`, RG-005) ; couverture (`hy-coverage`). Le formulaire est affiché à
 * la demande ; l'enregistrement et les erreurs sont visibles sans défilement (notification flottante).
 */
@Component({
  selector: 'hy-profile',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    TranslocoPipe,
    InfoListComponent,
    NoticeComponent,
    PageHeaderComponent,
    SectionCardComponent,
    CoverageComponent,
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
  private readonly runner = inject(ActionRunner);
  private readonly feedback = inject(ActionFeedback);
  private readonly session = inject(PatientSession);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly maxLengths = PROFILE_MAX_LENGTHS;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly state: ActionState = { busy: this.busy, error: this.error };
  /** Profil lu (les écrans protégés par `registrationGuard` ne s'ouvrent qu'avec un profil). */
  protected readonly profile = computed(() => this.session.profile() as PatientProfile);
  protected readonly communes = signal<ReferentialItem[]>([]);
  /** Formulaire affiché à la demande (« Modifier mon profil »), à la place de la lecture. */
  protected readonly formOpen = signal(false);
  /** Champs manquants pour réserver (RG-005). */
  protected readonly missing = computed(() => this.profile().missingFields ?? []);

  protected readonly form = this.fb.nonNullable.group({
    lastName: ['', [Validators.required, Validators.maxLength(PROFILE_MAX_LENGTHS.name)]],
    firstName: ['', [Validators.required, Validators.maxLength(PROFILE_MAX_LENGTHS.name)]],
    dateOfBirth: ['', [Validators.required, adultValidator]],
    gender: [''],
    address: ['', Validators.maxLength(PROFILE_MAX_LENGTHS.address)],
    communeCode: [''],
    email: ['', [Validators.email, Validators.maxLength(PROFILE_MAX_LENGTHS.email)]],
    emergencyName: ['', Validators.maxLength(PROFILE_MAX_LENGTHS.name)],
    emergencyPhone: ['', Validators.maxLength(PROFILE_MAX_LENGTHS.phone)],
  });

  async ngOnInit(): Promise<void> {
    try {
      this.communes.set(await this.api.invoke(listReferentials, { kind: 'communes' }));
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    }
  }

  /** Informations du profil en lecture ; une valeur absente devient « Non renseigné ». */
  protected summaryItems(current: PatientProfile): InfoItem[] {
    const t = (key: string): string => this.transloco.translate(key);
    const emergency = current.emergencyContact;
    return [
      { label: `${t('profile.fields.firstName')} / ${t('profile.fields.lastName')}`, value: `${orEmpty(current.firstName)} ${orEmpty(current.lastName)}`.trim() },
      { label: t('profile.fields.dateOfBirth'), value: current.dateOfBirth },
      { label: t('profile.fields.gender'), value: current.gender ? t(`profile.gender.${current.gender}`) : null },
      { label: t('profile.fields.phone'), value: current.phone },
      { label: t('profile.fields.email'), value: current.email },
      { label: t('profile.fields.address'), value: current.address },
      { label: t('profile.fields.commune'), value: this.communeLabel(current.communeCode) },
      { label: t('profile.fields.emergencyContact'), value: emergency ? `${orEmpty(emergency.name)} ${orEmpty(emergency.phone)}`.trim() : null },
    ];
  }

  /** Libellé de la commune d'après le référentiel ; le code s'il est inconnu, vide s'il n'y en a pas. */
  protected communeLabel(code: string | undefined): string {
    return this.communes().find((item) => item.code === code)?.label ?? orEmpty(code);
  }

  /** Ouvre le formulaire pré-rempli et y place le focus. */
  protected openForm(): void {
    const current = this.profile();
    this.form.reset({
      lastName: orEmpty(current.lastName),
      firstName: orEmpty(current.firstName),
      dateOfBirth: orEmpty(current.dateOfBirth),
      gender: orEmpty(current.gender),
      address: orEmpty(current.address),
      communeCode: orEmpty(current.communeCode),
      email: orEmpty(current.email),
      emergencyName: orEmpty(current.emergencyContact?.name),
      emergencyPhone: orEmpty(current.emergencyContact?.phone),
    });
    this.error.set(null);
    this.formOpen.set(true);
    focusAfterRender(this.injector, this.host, '.profile__form input');
  }

  /** Referme le formulaire, abandonne la saisie et rend le focus au bouton d'ouverture. */
  protected closeForm(): void {
    this.formOpen.set(false);
    focusAfterRender(this.injector, this.host, '.profile__open-form');
  }

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const raw = this.form.getRawValue();
    const emergencyName = raw.emergencyName.trim();
    const emergencyPhone = raw.emergencyPhone.trim();
    const changes = {
      firstName: raw.firstName.trim(),
      lastName: raw.lastName.trim(),
      dateOfBirth: raw.dateOfBirth,
      gender: raw.gender || undefined,
      address: raw.address.trim() || undefined,
      communeCode: raw.communeCode || undefined,
      email: raw.email.trim() || undefined,
      emergencyContact: emergencyName || emergencyPhone ? { name: emergencyName, phone: emergencyPhone } : undefined,
    };
    const saved = await this.runner.run(this.state, async () => {
      this.session.setProfile(await this.api.invoke(updateMyPatientProfile, { body: toProfileInput(this.profile(), changes) }));
    });
    if (saved) {
      this.formOpen.set(false);
      this.feedback.success('profile.saved');
      focusAfterRender(this.injector, this.host, '.profile__open-form');
    }
  }
}
