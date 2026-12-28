import { toSignal } from '@angular/core/rxjs-interop';
import { ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import {
  addSite,
  Api,
  createEstablishment,
  Document,
  Establishment,
  EstablishmentInput,
  getEstablishment,
  listReferentials,
  listSites,
  listVerificationDocuments,
  ReferentialItem,
  Site,
  submitEstablishmentForVerification,
  updateEstablishment,
  uploadVerificationDocument,
} from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import {
  ActiveEstablishmentService,
  ESTABLISHMENT_ADMIN_ROLE,
  ESTABLISHMENT_PRACTITIONER_ROLE,
  hasEstablishmentRole,
  EstablishmentNamesService,
  TokenRefreshService,
} from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  InfoListComponent,
  NoticeComponent,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';

import { MapComponent, MapPosition } from '@healthy/shared/map';
import { checkDocumentFile } from '../../core/document-file';
import { focusAfterRender } from '../../core/focus';
import { orEmpty } from '../../core/text';
import { ActionFeedback } from '../../core/action-feedback';

/** Types d'établissement du contrat (`EstablishmentInput.kind`). */
export const ESTABLISHMENT_KINDS: readonly EstablishmentInput['kind'][] = ['practice', 'clinic', 'medical_centre', 'hospital', 'maternity'];

/** Longueurs maximales des champs texte. */
export const ESTABLISHMENT_MAX_LENGTHS = { name: 200, legalId: 50, phone: 30, siteName: 200, address: 300 } as const;

/** Latitude et longitude vont ensemble (les deux ou aucune) et restent dans leurs bornes ; la commune seule est acceptée (US-008 c2). */
function positionValidator(group: AbstractControl): ValidationErrors | null {
  const value = group.value as { latitude: string; longitude: string };
  const latitude = value.latitude.trim();
  const longitude = value.longitude.trim();
  if (latitude === '' && longitude === '') {
    return null;
  }
  if (latitude === '' || longitude === '') {
    return { positionIncomplete: true };
  }
  const lat = Number(latitude);
  const lon = Number(longitude);
  return Number.isFinite(lat) && Number.isFinite(lon) && Math.abs(lat) <= 90 && Math.abs(lon) <= 180 ? null : { positionRange: true };
}

/** Adresse ou point de repère : l'un des deux est exigé pour un site complet (RG-012), sans quoi l'établissement ne peut être soumis. */
function addressOrLandmarkValidator(group: AbstractControl): ValidationErrors | null {
  const value = group.value as { addressLine: string; landmark: string };
  return value.addressLine.trim() === '' && value.landmark.trim() === '' ? { addressOrLandmark: true } : null;
}

/** Texte non vide une fois les espaces retirés (`Validators.required` accepte une saisie faite d'espaces). */
function notBlankValidator(control: AbstractControl): ValidationErrors | null {
  return (control.value as string).trim() === '' ? { required: true } : null;
}

/** Horaires d'un site enregistré, lisibles : le texte saisi (`{ text }`), sinon chaque entrée « clé : valeur ». */
export function openingHoursText(openingHours: Site['openingHours']): string {
  if (!openingHours) {
    return '';
  }
  const text = (openingHours as { text?: unknown }).text;
  if (typeof text === 'string') {
    return text;
  }
  return Object.entries(openingHours as Record<string, unknown>).map(([key, value]) => `${key} : ${String(value)}`).join(' · ');
}

/**
 * Mon établissement (US-008, US-009, D16) : création (le créateur en devient administrateur, claim attendu par rafraîchissement
 * du jeton, D7), informations, sites (commune seule acceptée, position par géolocalisation ou saisie, sans carte), autorisation d'exercer,
 * soumission, statut avec l'explication « vérifié, non publié » et accès aux écrans réservés à l'administrateur.
 */
@Component({
  selector: 'hy-establishment',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    TranslocoPipe,
    EmptyStateComponent,
    InfoListComponent,
    MapComponent,
    NoticeComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './establishment.component.html',
  styleUrl: './establishment.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EstablishmentComponent {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly tokens = inject(TokenRefreshService);
  protected readonly auth = inject(AuthService);
  private readonly names = inject(EstablishmentNamesService);
  protected readonly active = inject(ActiveEstablishmentService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly kinds = ESTABLISHMENT_KINDS;
  protected readonly maxLengths = ESTABLISHMENT_MAX_LENGTHS;
  protected readonly establishment = signal<Establishment | null>(null);
  protected readonly sites = signal<Site[]>([]);
  protected readonly documents = signal<Document[]>([]);
  protected readonly communes = signal<ReferentialItem[]>([]);
  protected readonly neighbourhoods = signal<ReferentialItem[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly positionError = signal<string | null>(null);
  protected readonly pending = signal(false);
  protected readonly busy = signal(false);
  protected readonly createSubmitted = signal(false);
  protected readonly siteSubmitted = signal(false);
  /** Formulaire d'ajout de site affiché à la demande (bouton « Ajouter un site »), sous la liste des sites enregistrés. */
  protected readonly siteFormOpen = signal(false);
  /** Formulaire de création affiché à la demande (bouton « Créer un établissement »), lorsque l'utilisateur n'en a aucun. */
  protected readonly createFormOpen = signal(false);
  /** Formulaire des informations affiché à la demande (bouton « Modifier les informations »), à la place de la lecture. */
  protected readonly infoFormOpen = signal(false);
  protected readonly openingHoursText = openingHoursText;
  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  protected readonly severity = statusSeverity;

  /** Aucun établissement ni choix en cours : l'écran propose la création. */
  protected readonly showCreate = computed(() => this.active.establishmentId() === null && this.auth.establishments().length === 0);
  protected readonly hasChoice = computed(() => this.active.establishmentId() === null && this.auth.establishments().length > 0);
  protected readonly isAdmin = computed(() => {
    if (!this.auth.isKeycloakEnabled()) {
      return true;
    }
    const activeId = this.active.establishmentId();
    return this.auth.establishments().some((m) => m.id === activeId && m.roles.includes(ESTABLISHMENT_ADMIN_ROLE));
  });
  /** Lien « Actes » : administrateur ou praticien de l'établissement actif (REV-12-002). */
  protected readonly canManageActs = computed(
    () =>
      this.isAdmin() ||
      hasEstablishmentRole(this.auth.establishments(), this.active.establishmentId(), [ESTABLISHMENT_PRACTITIONER_ROLE]),
  );
  protected readonly status = computed(() => orEmpty(this.establishment()?.status));
  /** Identifiant de l'établissement affiché : les actions ne sont atteignables que lorsqu'il est chargé. */
  private get currentId(): string {
    return this.establishment()?.id as string;
  }

  protected readonly canSubmit = computed(() => ['draft', 'rejected'].includes(this.status()));
  protected readonly notPublished = computed(
    () => this.status() === 'verified' && (this.establishment()?.publicationBlockers ?? []).includes('no_verified_practitioner'),
  );
  /**
   * Type du justificatif d'autorisation, quel que soit le type d'établissement : Compliance ne rattache à un établissement que
   * `establishment_authorisation` (`practice_authorisation` est une pièce de professionnel, RCT-12-08).
   */
  protected readonly authorisationKind = 'establishment_authorisation';

  protected readonly createForm = this.newEstablishmentForm();
  protected readonly infoForm = this.newEstablishmentForm();
  protected readonly siteForm = this.fb.nonNullable.group(
    {
      name: ['', [Validators.required, Validators.maxLength(ESTABLISHMENT_MAX_LENGTHS.siteName)]],
      communeCode: ['', Validators.required],
      neighbourhoodCode: [''],
      addressLine: ['', Validators.maxLength(ESTABLISHMENT_MAX_LENGTHS.address)],
      landmark: ['', Validators.maxLength(ESTABLISHMENT_MAX_LENGTHS.address)],
      latitude: [''],
      longitude: [''],
      openingHours: ['', [Validators.required, notBlankValidator]],
    },
    { validators: [positionValidator, addressOrLandmarkValidator] },
  );

  private readonly siteValue = toSignal(this.siteForm.valueChanges, { initialValue: this.siteForm.getRawValue() });
  /** Quartiers de la commune choisie (D7) ; aucun tant qu'aucune commune n'est choisie. */
  protected readonly siteNeighbourhoods = computed(() => {
    const commune = this.siteValue().communeCode;
    return commune ? this.neighbourhoods().filter((item) => item.parentCode === commune) : [];
  });
  /** Point marqué sur la carte du site : les coordonnées saisies si elles sont complètes et dans leurs bornes, sinon aucun. */
  protected readonly sitePoint = computed<MapPosition | null>(() => {
    const { latitude = '', longitude = '' } = this.siteValue();
    if (latitude.trim() === '' || longitude.trim() === '') {
      return null;
    }
    const lat = Number(latitude);
    const lng = Number(longitude);
    return Number.isFinite(lat) && Number.isFinite(lng) && Math.abs(lat) <= 90 && Math.abs(lng) <= 180 ? { latitude: lat, longitude: lng } : null;
  });

  constructor() {
    this.siteForm.controls.communeCode.valueChanges.subscribe(() => this.siteForm.controls.neighbourhoodCode.setValue(''));
    effect(() => {
      const id = this.active.establishmentId();
      untracked(() => void this.load(id));
    });
  }

  protected async create(): Promise<void> {
    this.createSubmitted.set(true);
    this.pending.set(false);
    if (this.createForm.invalid) {
      this.createForm.markAllAsTouched();
      return;
    }
    await this.run(async () => {
      const created = await this.api.invoke(createEstablishment, {
        'Idempotency-Key': crypto.randomUUID(),
        body: this.toInput(this.createForm.getRawValue()),
      });
      this.createFormOpen.set(false);
      this.feedback.success('establishment.created');
      // Staff crée l'appartenance de l'administrateur puis pose le claim de façon asynchrone (D7).
      const ready = await this.tokens.refreshUntil((auth) => auth.establishments().some((m) => m.id === created.id));
      if (!ready || !created.id) {
        this.pending.set(true);
        return;
      }
      this.active.set(created.id);
      await this.names.load();
    });
  }

  protected async saveInfo(): Promise<void> {
    const id = this.currentId;
    if (this.infoForm.invalid) {
      this.infoForm.markAllAsTouched();
      return;
    }
    await this.run(async () => {
      const updated = await this.api.invoke(updateEstablishment, {
        establishmentId: id,
        'X-Establishment-Id': id,
        body: this.toInput(this.infoForm.getRawValue()),
      });
      this.show(updated);
      this.infoFormOpen.set(false);
      this.feedback.success('establishment.infoSaved');
      await this.names.load();
    });
  }

  protected async submit(): Promise<void> {
    const id = this.currentId;
    await this.run(async () => {
      this.show(await this.api.invoke(submitEstablishmentForVerification, { establishmentId: id, 'X-Establishment-Id': id }));
      this.feedback.success('establishment.submittedNotice');
    });
  }

  /** Libellé d'un quartier du référentiel ; le code s'il est inconnu. */
  protected neighbourhoodLabel(code: string | undefined): string {
    return this.neighbourhoods().find((item) => item.code === code)?.label ?? orEmpty(code);
  }

  /** Point choisi par un clic sur la carte : les coordonnées du formulaire sont renseignées (6 décimales, D12). */
  protected pickPoint(point: MapPosition): void {
    this.siteForm.patchValue({ latitude: point.latitude.toFixed(6), longitude: point.longitude.toFixed(6) });
  }

  /** Libellé d'une commune du référentiel ; le code s'il est inconnu. */
  protected communeLabel(code: string | undefined): string {
    return this.communes().find((commune) => commune.code === code)?.label ?? orEmpty(code);
  }

  /** Ouvre le formulaire de création (vide) et y place le focus. */
  protected openCreateForm(): void {
    this.createFormOpen.set(true);
    focusAfterRender(this.injector, this.host, '.establishment__create input');
  }

  /** Referme le formulaire de création, efface la saisie et rend le focus au bouton d'ouverture. */
  protected closeCreateForm(): void {
    this.createForm.reset();
    this.createSubmitted.set(false);
    this.createFormOpen.set(false);
    focusAfterRender(this.injector, this.host, '.establishment__open-create');
  }

  /** Ouvre le formulaire des informations (pré-rempli) et referme celui du site, sans rien enregistrer (un seul formulaire à la fois). */
  protected openInfoForm(): void {
    this.closeSiteForm();
    this.infoFormOpen.set(true);
    focusAfterRender(this.injector, this.host, '.establishment__info-form input');
  }

  /** Referme le formulaire des informations, rétablit les valeurs courantes et rend le focus au bouton d'ouverture. */
  protected closeInfoForm(): void {
    this.discardInfoForm();
    focusAfterRender(this.injector, this.host, '.establishment__open-info');
  }

  /** Ouvre le formulaire d'ajout de site et referme celui des informations, sans rien enregistrer ; le focus va au premier champ. */
  protected openSiteForm(): void {
    this.discardInfoForm();
    this.siteFormOpen.set(true);
    focusAfterRender(this.injector, this.host, '.establishment__site input');
  }

  /** Annule l'ajout de site : le formulaire se referme et le focus revient au bouton d'ouverture. */
  protected cancelSiteForm(): void {
    this.closeSiteForm();
    focusAfterRender(this.injector, this.host, '.establishment__open-site');
  }

  /** Referme le formulaire des informations sans toucher au focus et rétablit les valeurs courantes. */
  private discardInfoForm(): void {
    this.fillInfoForm(this.establishment() as Establishment);
    this.infoFormOpen.set(false);
  }

  /** Ferme le formulaire d'ajout de site et efface la saisie. */
  protected closeSiteForm(): void {
    this.siteForm.reset();
    this.siteSubmitted.set(false);
    this.positionError.set(null);
    this.siteFormOpen.set(false);
  }

  protected async addSite(): Promise<void> {
    const id = this.currentId;
    this.siteSubmitted.set(true);
    if (this.siteForm.invalid) {
      this.siteForm.markAllAsTouched();
      return;
    }
    const raw = this.siteForm.getRawValue();
    const hasPosition = raw.latitude.trim() !== '';
    // Horaires exigés par le formulaire (site complet, RG-012) : texte libre transmis comme objet.
    const openingHours = { text: raw.openingHours.trim() };
    await this.run(async () => {
      await this.api.invoke(addSite, {
        establishmentId: id,
        'X-Establishment-Id': id,
        'Idempotency-Key': crypto.randomUUID(),
        body: {
          name: raw.name.trim(),
          communeCode: raw.communeCode,
          neighbourhoodCode: raw.neighbourhoodCode || undefined,
          addressLine: raw.addressLine.trim() || undefined,
          landmark: raw.landmark.trim() || undefined,
          location: hasPosition ? { latitude: Number(raw.latitude), longitude: Number(raw.longitude) } : undefined,
          openingHours,
        },
      });
      this.feedback.success('establishment.sites.added');
      this.closeSiteForm();
      this.sites.set(await this.api.invoke(listSites, { establishmentId: id, 'X-Establishment-Id': id }));
    });
  }

  /** Renseigne la position à partir de la géolocalisation du navigateur ; en cas d'échec, invite à saisir les coordonnées. */
  protected useMyPosition(): void {
    this.positionError.set(null);
    if (!('geolocation' in navigator)) {
      this.positionError.set(this.transloco.translate('establishment.sites.positionUnavailable'));
      return;
    }
    navigator.geolocation.getCurrentPosition(
      (position) => {
        this.siteForm.patchValue({
          latitude: String(position.coords.latitude),
          longitude: String(position.coords.longitude),
        });
      },
      () => this.positionError.set(this.transloco.translate('establishment.sites.positionUnavailable')),
    );
  }

  protected async onAuthorisation(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    const id = this.currentId;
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
        body: { file, kind: this.authorisationKind, subjectId: id },
      });
      this.feedback.success('establishment.authorisation.uploaded');
      this.documents.set(await this.api.invoke(listVerificationDocuments, { subjectId: id }));
    });
    input.value = '';
  }

  private async load(id: string | null): Promise<void> {
    this.error.set(null);
    this.establishment.set(null);
    // Un autre établissement est affiché : aucun formulaire du précédent ne reste ouvert.
    this.infoFormOpen.set(false);
    this.closeSiteForm();
    if (id === null) {
      return;
    }
    await this.run(async () => {
      const [establishment, sites, documents, communes, neighbourhoods] = await Promise.all([
        this.api.invoke(getEstablishment, { establishmentId: id, 'X-Establishment-Id': id }),
        this.api.invoke(listSites, { establishmentId: id, 'X-Establishment-Id': id }),
        this.api.invoke(listVerificationDocuments, { subjectId: id }),
        this.api.invoke(listReferentials, { kind: 'communes' }),
        this.api.invoke(listReferentials, { kind: 'neighbourhoods' }),
      ]);
      this.show(establishment);
      this.sites.set(sites);
      this.documents.set(documents);
      this.communes.set(communes);
      this.neighbourhoods.set(neighbourhoods);
    });
  }

  private show(establishment: Establishment): void {
    this.establishment.set(establishment);
    this.fillInfoForm(establishment);
  }

  private fillInfoForm(establishment: Establishment): void {
    this.infoForm.reset(
      {
        name: orEmpty(establishment.name),
        kind: orEmpty(establishment.kind),
        legalId: orEmpty(establishment.legalId),
        phone: orEmpty(establishment.phone),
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

  private toInput(raw: { name: string; kind: string; legalId: string; phone: string }): EstablishmentInput {
    return {
      name: raw.name.trim(),
      kind: raw.kind as EstablishmentInput['kind'],
      legalId: raw.legalId.trim() || undefined,
      phone: raw.phone.trim() || undefined,
    };
  }

  private newEstablishmentForm() {
    return this.fb.nonNullable.group({
      name: ['', [Validators.required, Validators.maxLength(ESTABLISHMENT_MAX_LENGTHS.name)]],
      kind: ['', Validators.required],
      legalId: ['', Validators.maxLength(ESTABLISHMENT_MAX_LENGTHS.legalId)],
      phone: ['', Validators.maxLength(ESTABLISHMENT_MAX_LENGTHS.phone)],
    });
  }
}
