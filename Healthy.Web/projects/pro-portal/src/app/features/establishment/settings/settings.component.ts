import { ChangeDetectionStrategy, Component, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, EstablishmentSettings, getEstablishmentSettings, updateEstablishmentSettings } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import { FORM_FIELD_DEFAULTS, InfoListComponent, NoticeComponent, PageHeaderComponent, SectionCardComponent } from '@healthy/shared/ui';
import { ActionFeedback } from '../../../core/action-feedback';
import { focusAfterRender } from '../../../core/focus';

/** Bornes des paramètres d'établissement (contrat `EstablishmentSettings`, D11) ; le serveur les revérifie (`directory.setting_out_of_bounds`). */
export const SETTINGS_BOUNDS = {
  bookingHorizonDays: { min: 7, max: 180 },
  minimumNoticeHours: { min: 0, max: 72 },
  freeCancellationHours: { min: 0, max: 72 },
  depositPercent: { min: 0, max: 100 },
  remindersMax: 5,
} as const;

/** Format d'un rappel : `PT<n>H`, `PT<n>M` (n de 1 à 999) ou `D-1@HH:MM` (contrat). */
export const REMINDER_PATTERN = /^(PT[1-9][0-9]{0,2}[HM]|D-1@([01][0-9]|2[0-3]):[0-5][0-9])$/;

/** Liste de rappels saisie séparée par des virgules, vide autorisée. */
export function parseReminders(text: string): string[] {
  return text
    .split(',')
    .map((part) => part.trim())
    .filter((part) => part !== '');
}

function remindersValidator(control: AbstractControl): ValidationErrors | null {
  const items = parseReminders(control.value as string);
  return items.length <= SETTINGS_BOUNDS.remindersMax && items.every((item) => REMINDER_PATTERN.test(item)) ? null : { reminders: true };
}

const integerIn = (bounds: { min: number; max: number }) => [
  Validators.required,
  Validators.min(bounds.min),
  Validators.max(bounds.max),
  Validators.pattern(/^-?\d+$/),
];

/** Paramètres de l'établissement (US-019) : bornes locales alignées sur le contrat, chaque enregistrement crée une version ; écran de l'`establishment_admin`. */
@Component({
  selector: 'hy-settings',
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
  ],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './settings.component.html',
  styleUrl: './settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsComponent {
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly active = inject(ActiveEstablishmentService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly bounds = SETTINGS_BOUNDS;
  protected readonly version = signal<EstablishmentSettings | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly saved = signal(false);
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  /** Formulaire affiché à la demande (bouton « Modifier les paramètres »), à la place de la lecture des valeurs en vigueur. */
  protected readonly formOpen = signal(false);

  protected readonly form = this.fb.nonNullable.group({
    bookingHorizonDays: ['60', integerIn(SETTINGS_BOUNDS.bookingHorizonDays)],
    minimumNoticeHours: ['2', integerIn(SETTINGS_BOUNDS.minimumNoticeHours)],
    freeCancellationHours: ['24', integerIn(SETTINGS_BOUNDS.freeCancellationHours)],
    depositPercent: ['0', integerIn(SETTINGS_BOUNDS.depositPercent)],
    onSitePaymentAllowed: [true],
    reminders: ['', remindersValidator],
  });

  constructor() {
    effect(() => {
      const id = this.active.establishmentId();
      untracked(() => void this.load(id));
    });
  }

  protected openForm(): void {
    this.saved.set(false);
    this.formOpen.set(true);
    focusAfterRender(this.injector, this.host, '.settings__form input');
  }

  /** Referme le formulaire, rétablit les valeurs en vigueur et rend le focus au bouton d'ouverture. */
  protected closeForm(): void {
    this.fillForm(this.version() as EstablishmentSettings);
    this.formOpen.set(false);
    focusAfterRender(this.injector, this.host, '.settings__open-form');
  }

  protected async save(): Promise<void> {
    const id = this.active.establishmentId();
    this.submitted.set(true);
    this.saved.set(false);
    if (!id || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const raw = this.form.getRawValue();
    await this.run(async () => {
      this.show(
        await this.api.invoke(updateEstablishmentSettings, {
          establishmentId: id,
          'X-Establishment-Id': id,
          body: {
            bookingHorizonDays: Number(raw.bookingHorizonDays),
            minimumNoticeHours: Number(raw.minimumNoticeHours),
            freeCancellationHours: Number(raw.freeCancellationHours),
            onSitePaymentAllowed: raw.onSitePaymentAllowed,
            depositPercent: Number(raw.depositPercent),
            reminders: parseReminders(raw.reminders),
          },
        }),
      );
      this.formOpen.set(false);
      this.saved.set(true);
      this.feedback.success('settings.saved');
    });
  }

  private async load(id: string | null): Promise<void> {
    if (id === null) {
      return;
    }
    await this.run(async () => this.show(await this.api.invoke(getEstablishmentSettings, { establishmentId: id, 'X-Establishment-Id': id })));
  }

  private show(settings: EstablishmentSettings): void {
    this.version.set(settings);
    this.fillForm(settings);
  }

  private fillForm(settings: EstablishmentSettings): void {
    this.submitted.set(false);
    this.form.reset({
      bookingHorizonDays: String(settings.bookingHorizonDays ?? 60),
      minimumNoticeHours: String(settings.minimumNoticeHours ?? 2),
      freeCancellationHours: String(settings.freeCancellationHours ?? 24),
      depositPercent: String(settings.depositPercent ?? 0),
      onSitePaymentAllowed: settings.onSitePaymentAllowed ?? true,
      reminders: (settings.reminders ?? []).join(', '),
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
