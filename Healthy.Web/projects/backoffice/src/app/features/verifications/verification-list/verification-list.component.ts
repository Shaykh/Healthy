import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { Verification } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  NotificationService,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';
import { VerificationsService } from '../verifications.service';

/** File des vérifications en attente : professionnels et établissements fusionnés, plus ancienne soumission d'abord (US-012). */
@Component({
  selector: 'app-verification-list',
  imports: [
    DatePipe,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    MatTableModule,
    TranslocoPipe,
    EmptyStateComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './verification-list.component.html',
  styleUrl: './verification-list.component.scss',
})
export class VerificationListComponent {
  private readonly api = inject(VerificationsService);
  private readonly router = inject(Router);
  private readonly messages = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);

  readonly columns = ['name', 'kind', 'status', 'submittedAt', 'actions'];
  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  readonly severity = statusSeverity;
  readonly rows = signal<Verification[]>([]);
  readonly loading = signal(true);

  constructor() {
    void this.load();
  }

  /** Ouvre le dossier d'une vérification. */
  open(row: Verification): void {
    void this.router.navigate(['/verifications', row.subjectKind, row.subjectId]);
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.rows.set(await this.api.listPending());
    } catch (err) {
      this.rows.set([]);
      this.messages.add({
        severity: 'error',
        summary: this.transloco.translate('verifications.errorTitle'),
        detail: httpErrorDetail(err, this.transloco),
        life: 8000,
      });
    } finally {
      this.loading.set(false);
    }
  }
}
