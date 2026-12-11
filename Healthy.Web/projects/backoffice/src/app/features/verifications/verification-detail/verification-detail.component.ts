import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { DocumentRef } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  InfoListComponent,
  type InfoItem,
  NoticeComponent,
  NotificationService,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';
import { VerificationsService, type SubjectKind } from '../verifications.service';

/** Dossier affiché : champs libellés, justificatifs et sites. */
interface FileView {
  kind: SubjectKind;
  id: string;
  title: string;
  status: string;
  fields: { label: string; value: string }[];
  documents: DocumentRef[];
  sites: string[];
}

/**
 * Dossier de vérification d'un professionnel ou d'un établissement (US-012) : justificatifs ouverts par un lien de
 * 5 minutes, validation, refus dont le motif est obligatoire (RG-014).
 */
@Component({
  selector: 'app-verification-detail',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    TranslocoPipe,
    EmptyStateComponent,
    InfoListComponent,
    NoticeComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './verification-detail.component.html',
  styleUrl: './verification-detail.component.scss',
})
export class VerificationDetailComponent {
  private readonly api = inject(VerificationsService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);

  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  readonly severity = statusSeverity;
  readonly file = signal<FileView | null>(null);
  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly busy = signal(false);
  readonly rejecting = signal(false);

  /** Motif du refus : obligatoire, espaces seuls refusés. */
  readonly reason = new FormControl('', { nonNullable: true });
  private readonly reasonValue = toSignal(this.reason.valueChanges, { initialValue: '' });
  readonly reasonBlank = computed(() => this.reasonValue().trim() === '');

  constructor() {
    void this.load();
  }

  /** Informations du dossier pour la grille en lecture (libellés traduits). */
  infoItems(file: FileView): InfoItem[] {
    return file.fields.map((field) => ({ label: this.transloco.translate(field.label), value: field.value }));
  }

  /** Retourne à la file des vérifications. */
  back(): void {
    void this.router.navigate(['/verifications']);
  }

  /** Ouvre un justificatif dans un nouvel onglet par son lien signé. */
  async openDocument(documentId: string): Promise<void> {
    try {
      const link = await this.api.documentLink(documentId);
      if (link.url) {
        window.open(link.url, '_blank', 'noopener');
      }
    } catch (err) {
      this.fail(err);
    }
  }

  /** Valide le dossier puis revient à la file. */
  async approve(): Promise<void> {
    const file = this.file();
    if (!file) {
      return;
    }
    this.busy.set(true);
    try {
      await this.api.verify(file.kind, file.id);
      this.succeed('verifications.approved');
    } catch (err) {
      this.fail(err);
    } finally {
      this.busy.set(false);
    }
  }

  /** Affiche le formulaire de refus. */
  startReject(): void {
    this.rejecting.set(true);
  }

  /** Abandonne le refus. */
  cancelReject(): void {
    this.rejecting.set(false);
    this.reason.reset('');
  }

  /** Refuse le dossier ; sans motif, rien n'est envoyé. */
  async submitReject(): Promise<void> {
    const file = this.file();
    this.reason.markAsTouched();
    if (!file || this.reasonBlank()) {
      return;
    }
    this.busy.set(true);
    try {
      await this.api.reject(file.kind, file.id, this.reason.value);
      this.succeed('verifications.rejected');
    } catch (err) {
      this.fail(err);
    } finally {
      this.busy.set(false);
    }
  }

  private succeed(key: string): void {
    this.messages.add({ severity: 'success', summary: this.transloco.translate(key) });
    void this.router.navigate(['/verifications']);
  }

  private fail(err: unknown): void {
    this.messages.add({
      severity: 'error',
      summary: this.transloco.translate('verifications.errorTitle'),
      detail: httpErrorDetail(err, this.transloco),
      life: 8000,
    });
  }

  private async load(): Promise<void> {
    const kind = this.route.snapshot.paramMap.get('kind');
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    try {
      if (kind === 'professional') {
        const p = await this.api.getProfessionalFile(id);
        this.file.set({
          kind,
          id,
          title: `${p.firstName ?? ''} ${p.lastName ?? ''}`.trim(),
          status: p.verificationStatus ?? 'draft',
          fields: [
            { label: 'verifications.fields.profession', value: p.profession ?? '—' },
            { label: 'verifications.fields.orderNumber', value: p.orderNumber ?? '—' },
          ],
          documents: p.documents ?? [],
          sites: [],
        });
      } else if (kind === 'establishment') {
        const f = await this.api.getEstablishmentFile(id);
        this.file.set({
          kind,
          id,
          title: f.establishment.name ?? '',
          status: f.establishment.status ?? 'draft',
          fields: [
            { label: 'verifications.fields.kind', value: f.establishment.kind ?? '—' },
            { label: 'verifications.fields.legalId', value: f.establishment.legalId ?? '—' },
          ],
          documents: f.documents,
          sites: f.sites.map((s) => s.name ?? ''),
        });
      } else {
        this.loadFailed.set(true);
      }
    } catch {
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }
}
