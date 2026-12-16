import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatTableModule } from '@angular/material/table';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { EstablishmentSummary, SupportProfessionalAccount } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  InfoListComponent,
  NotificationService,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';
import { SupportPatientSearchComponent } from '../support-patient-search/support-patient-search.component';
import { SupportService } from '../support.service';

/**
 * Support : recherche d'un compte professionnel par e-mail et fiche administrative (US-016 partielle, RG-019).
 * Aucun justificatif ni motif de refus n'est affiché ; chaque consultation est journalisée par le serveur.
 */
@Component({
  selector: 'app-support-search',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatTableModule,
    TranslocoPipe,
    EmptyStateComponent,
    InfoListComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    SupportPatientSearchComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './support-search.component.html',
  styleUrl: './support-search.component.scss',
})
export class SupportSearchComponent {
  private readonly api = inject(SupportService);
  private readonly messages = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);

  readonly membershipColumns = ['establishment', 'roles', 'status'];
  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  readonly severity = statusSeverity;
  readonly email = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] });
  readonly accounts = signal<SupportProfessionalAccount[]>([]);
  /** Établissements des appartenances, par identifiant (RCT-12-21) ; vide tant qu'ils ne sont pas connus (échec ou absence : l'identifiant sert de repli). */
  readonly establishments = signal<ReadonlyMap<string, EstablishmentSummary>>(new Map());
  /** Vrai après une recherche aboutie : distingue « aucun résultat » de « pas encore cherché ». */
  readonly searched = signal(false);
  readonly busy = signal(false);

  /** Recherche par e-mail ; une adresse absente ou invalide n'appelle rien. */
  async search(): Promise<void> {
    this.email.markAsTouched();
    if (this.email.invalid) {
      return;
    }
    this.busy.set(true);
    this.searched.set(false);
    try {
      const accounts = await this.api.searchProfessionals(this.email.value);
      this.establishments.set(await this.loadEstablishments(accounts));
      this.accounts.set(accounts);
      this.searched.set(true);
    } catch (err) {
      this.accounts.set([]);
      this.establishments.set(new Map());
      this.messages.add({
        severity: 'error',
        summary: this.transloco.translate('support.errorTitle'),
        detail: httpErrorDetail(err, this.transloco),
        life: 8000,
      });
    } finally {
      this.busy.set(false);
    }
  }

  /** Libellé d'un type d'établissement ; le code brut s'il n'est pas traduit. */
  kindLabel(kind: string): string {
    return this.translated(`support.kinds.${kind}`, kind);
  }

  /** Libellé d'un statut d'établissement ; le code brut s'il n'est pas traduit. */
  establishmentStatusLabel(status: string): string {
    return this.translated(`verifications.status.${status}`, status);
  }

  private translated(key: string, fallback: string): string {
    const label = this.transloco.translate(key);
    return label === key ? fallback : label;
  }

  /**
   * Un seul appel pour tous les établissements des appartenances ; aucun appel sans appartenance. Un échec n'empêche pas l'affichage de la fiche :
   * repli silencieux sur l'identifiant (RCT-12-21, S4), sans notification.
   */
  private async loadEstablishments(accounts: SupportProfessionalAccount[]): Promise<ReadonlyMap<string, EstablishmentSummary>> {
    const ids = [...new Set(accounts.flatMap((account) => account.memberships.map((m) => m.establishmentId).filter((id): id is string => !!id)))];
    if (ids.length === 0) {
      return new Map();
    }
    try {
      return new Map((await this.api.getEstablishments(ids)).map((e) => [e.id, e]));
    } catch {
      return new Map();
    }
  }
}
