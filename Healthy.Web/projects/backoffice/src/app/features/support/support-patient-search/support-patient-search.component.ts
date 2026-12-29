import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { PatientSummary, SupportPatientAccount } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  ConfirmService,
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  InfoListComponent,
  NoticeComponent,
  NotificationService,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';
import { SupportAppointmentsComponent } from '../support-appointments/support-appointments.component';
import { SupportService } from '../support.service';

/** Numéro E.164 : « + », un chiffre non nul, puis 7 à 14 chiffres (RG-019 : recherche exacte, aucun résultat partiel). */
const E164 = /^\+[1-9]\d{7,14}$/;

/**
 * Support : comptes patients (US-016, US-018). Recherche par téléphone E.164 exact, fiche administrative (téléphone masqué) et changement de
 * numéro (formulaire affiché à la demande, éléments d'identité vérifiés obligatoires, confirmation explicite). Consultations et changements
 * sont journalisés par le serveur.
 */
@Component({
  selector: 'app-support-patient-search',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    TranslocoPipe,
    EmptyStateComponent,
    InfoListComponent,
    NoticeComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    SupportAppointmentsComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './support-patient-search.component.html',
  styleUrl: './support-patient-search.component.scss',
})
export class SupportPatientSearchComponent {
  private readonly api = inject(SupportService);
  private readonly messages = inject(NotificationService);
  private readonly confirmation = inject(ConfirmService);
  private readonly transloco = inject(TranslocoService);

  readonly severity = statusSeverity;
  readonly phone = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(E164)] });
  readonly newPhone = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(E164)] });
  readonly identityCheck = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/\S/)] });

  readonly results = signal<PatientSummary[]>([]);
  /** Vrai après une recherche aboutie : distingue « aucun résultat » de « pas encore cherché ». */
  readonly searched = signal(false);
  readonly account = signal<SupportPatientAccount | null>(null);
  /** Formulaire de changement de numéro, affiché à la demande. */
  readonly changing = signal(false);
  /** Erreur du changement de numéro, affichée dans le formulaire (visible sans défilement). */
  readonly changeError = signal<string | null>(null);
  readonly busy = signal(false);

  /** Recherche par téléphone ; une saisie absente ou qui n'est pas au format E.164 n'appelle rien. */
  async search(): Promise<void> {
    this.phone.markAsTouched();
    if (this.phone.invalid) {
      return;
    }
    this.busy.set(true);
    this.searched.set(false);
    this.account.set(null);
    this.closeChange();
    try {
      this.results.set(await this.api.searchPatients(this.phone.value));
      this.searched.set(true);
    } catch (err) {
      this.results.set([]);
      this.notifyError('supportPatients.errorTitle', err);
    } finally {
      this.busy.set(false);
    }
  }

  /**
   * Ouvre la fiche administrative d'un compte (consultation journalisée par le serveur). La fiche déjà affichée n'est pas relue
   * (ANO-13-005 : chaque clic produisait un appel et une ligne d'audit).
   */
  async view(patientId: string): Promise<void> {
    if (this.busy() || this.account()?.id === patientId) {
      return;
    }
    this.closeChange();
    this.busy.set(true);
    try {
      await this.loadAccount(patientId);
    } finally {
      this.busy.set(false);
    }
  }

  /** Lit la fiche (consultation journalisée par le serveur) ; une erreur est notifiée. */
  private async loadAccount(patientId: string): Promise<void> {
    try {
      this.account.set(await this.api.getPatientAccount(patientId));
    } catch (err) {
      this.notifyError('supportPatients.errorTitle', err);
    }
  }

  /** Vide le numéro, les résultats et la fiche, puis replace le curseur dans le champ de recherche (ANO-13-005). */
  newSearch(input: HTMLInputElement): void {
    this.phone.reset('');
    this.results.set([]);
    this.searched.set(false);
    this.account.set(null);
    this.closeChange();
    input.focus();
  }

  openChange(): void {
    this.changeError.set(null);
    this.changing.set(true);
  }

  cancelChange(): void {
    this.closeChange();
  }

  /** Valide le formulaire puis demande une confirmation explicite avant d'appeler le serveur. */
  submitChange(): Promise<void> {
    this.newPhone.markAsTouched();
    this.identityCheck.markAsTouched();
    const account = this.account();
    if (!account?.id || this.newPhone.invalid || this.identityCheck.invalid) {
      return Promise.resolve();
    }
    const patientId = account.id;
    return new Promise<void>((resolve) => {
      this.confirmation.confirm({
        header: this.transloco.translate('supportPatients.change.confirmHeader'),
        message: this.transloco.translate('supportPatients.change.confirmMessage', { phone: this.newPhone.value.trim() }),
        icon: 'warning',
        danger: true,
        accept: () => void this.applyChange(patientId).then(resolve),
        reject: () => resolve(),
      });
    });
  }

  private async applyChange(patientId: string): Promise<void> {
    this.busy.set(true);
    this.changeError.set(null);
    try {
      await this.api.changePatientPhone(patientId, this.newPhone.value, this.identityCheck.value);
      this.messages.add({
        severity: 'success',
        summary: this.transloco.translate('supportPatients.change.successTitle'),
        detail: this.transloco.translate('supportPatients.change.success'),
        life: 8000,
      });
      this.closeChange();
      await this.loadAccount(patientId);
    } catch (err) {
      this.changeError.set(httpErrorDetail(err, this.transloco));
      this.notifyError('supportPatients.change.errorTitle', err);
    } finally {
      this.busy.set(false);
    }
  }

  private closeChange(): void {
    this.changing.set(false);
    this.changeError.set(null);
    this.newPhone.reset('');
    this.identityCheck.reset('');
  }

  private notifyError(titleKey: string, err: unknown): void {
    this.messages.add({ severity: 'error', summary: this.transloco.translate(titleKey), detail: httpErrorDetail(err, this.transloco), life: 8000 });
  }
}
