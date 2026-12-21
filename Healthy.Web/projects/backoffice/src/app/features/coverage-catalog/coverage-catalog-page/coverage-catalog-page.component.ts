import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTableModule } from '@angular/material/table';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { CoverageCatalogImport, CoverageCatalogVersionSummary } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  NotificationService,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';
import { CATALOG_FILE_EXAMPLE, parseCatalogFile } from '../coverage-catalog-file';
import { CoverageCatalogService } from '../coverage-catalog.service';

/** Aperçu d'un fichier lu, avant confirmation de l'import. */
export interface CatalogPreview {
  catalog: CoverageCatalogImport;
  serviceCount: number;
  establishmentCount: number;
}

/** Champ du fichier décrit sous « Format attendu du fichier » : nom JSON, clé de traduction de sa règle, et s'il appartient à une prestation. */
interface FormatField {
  name: string;
  key: string;
  nested: boolean;
}

/** Catalogue de couverture CMU (US-028) : dépôt d'un fichier JSON, aperçu, confirmation et historique des versions. */
@Component({
  selector: 'app-coverage-catalog-page',
  imports: [
    DatePipe,
    MatButtonModule,
    MatIconModule,
    MatTableModule,
    TranslocoPipe,
    EmptyStateComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './coverage-catalog-page.component.html',
  styleUrl: './coverage-catalog-page.component.scss',
})
export class CoverageCatalogPageComponent {
  private readonly api = inject(CoverageCatalogService);
  private readonly messages = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);

  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  readonly severity = statusSeverity;
  readonly columns = ['source', 'referenceDate', 'importedAt', 'importedBy', 'services', 'establishments', 'status'];
  /** Champs du fichier attendu (schéma `CoverageCatalogImport` du contrat), dans l'ordre de l'exemple. */
  readonly formatFields: readonly FormatField[] = [
    { name: 'source', key: 'source', nested: false },
    { name: 'referenceDate', key: 'referenceDate', nested: false },
    { name: 'coveredServices', key: 'coveredServices', nested: false },
    { name: 'code', key: 'serviceCode', nested: true },
    { name: 'label', key: 'serviceLabel', nested: true },
    { name: 'patientShareRate', key: 'servicePatientShareRate', nested: true },
    { name: 'conventionedEstablishmentIds', key: 'conventionedEstablishmentIds', nested: false },
  ];
  /** Exemple de fichier valide, affiché tel quel. */
  readonly formatExample = CATALOG_FILE_EXAMPLE;
  readonly versions = signal<CoverageCatalogVersionSummary[]>([]);
  readonly loading = signal(false);
  readonly importing = signal(false);
  readonly preview = signal<CatalogPreview | null>(null);
  /** Clé de traduction de l'erreur de lecture du fichier, le cas échéant. */
  readonly fileErrorKey = signal<string | null>(null);

  constructor() {
    void this.load();
  }

  /** Lit le fichier choisi et affiche son aperçu ; rien n'est envoyé avant la confirmation. */
  async onFile(file: File | null | undefined): Promise<void> {
    this.preview.set(null);
    this.fileErrorKey.set(null);
    if (!file) {
      return;
    }
    const parsed = parseCatalogFile(await file.text());
    if (parsed.ok) {
      this.preview.set({ catalog: parsed.catalog, serviceCount: parsed.serviceCount, establishmentCount: parsed.establishmentCount });
    } else {
      this.fileErrorKey.set(parsed.errorKey);
    }
  }

  /** Abandonne l'aperçu. */
  cancel(): void {
    this.preview.set(null);
    this.fileErrorKey.set(null);
  }

  /** Confirme l'import ; en cas de refus du serveur, l'aperçu est conservé. */
  async confirm(): Promise<void> {
    const preview = this.preview();
    if (!preview || this.importing()) {
      return;
    }
    this.importing.set(true);
    try {
      await this.api.import(preview.catalog);
      this.messages.add({ severity: 'success', summary: this.transloco.translate('coverageCatalog.imported'), detail: preview.catalog.source });
      this.preview.set(null);
      await this.load();
    } catch (err) {
      this.fail(err);
    } finally {
      this.importing.set(false);
    }
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.versions.set(await this.api.listVersions());
    } catch (err) {
      this.versions.set([]);
      this.fail(err);
    } finally {
      this.loading.set(false);
    }
  }

  private fail(err: unknown): void {
    this.messages.add({
      severity: 'error',
      summary: this.transloco.translate('coverageCatalog.errorTitle'),
      detail: httpErrorDetail(err, this.transloco),
      life: 8000,
    });
  }
}
