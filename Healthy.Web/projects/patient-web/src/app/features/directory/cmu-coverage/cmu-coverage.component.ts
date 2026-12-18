import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, CoverageCatalog, getCoverageCatalog, searchDirectory } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { NoticeComponent } from '@healthy/shared/ui';

/** Établissement conventionné affiché : nom lu dans les résultats de la recherche. */
interface ConventionedEstablishment {
  id: string;
  name: string;
}

/** Nombre maximal d'établissements nommés (le total du catalogue est toujours affiché). */
const MAX_NAMED = 30;

/** Taille de page de la recherche (maximum du contrat) et nombre maximal de pages lues : l'appel reste borné quel que soit le catalogue (REV-14-007). */
const SEARCH_PAGE_SIZE = 50;
const MAX_SEARCH_PAGES = 5;

/**
 * Couverture CMU (US-028, RG-029) : prestations couvertes, part restant à la charge, établissements conventionnés et date de
 * mise à jour du catalogue ; information seulement, sans vérification d'affiliation (hypothèse CMU). Catalogue absent
 * (`compliance.coverage_catalog_missing`) : message d'information, pas d'erreur technique. Écran public.
 */
@Component({
  selector: 'hy-cmu-coverage',
  imports: [DatePipe, RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent],
  template: `
    <section class="coverage-cmu">
      <h1 class="coverage-cmu__title">{{ 'directory.coverage.title' | transloco }}</h1>
      <p class="coverage-cmu__lead">{{ 'directory.coverage.lead' | transloco }}</p>
      @if (loading()) {
        <p class="coverage-cmu__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
      } @else if (missing()) {
        <app-ui-notice severity="info" class="coverage-cmu__missing">{{ 'directory.coverage.missing' | transloco }}</app-ui-notice>
      } @else if (error(); as message) {
        <app-ui-notice severity="danger" class="coverage-cmu__error">
          {{ message }}
          <button mat-button type="button" class="coverage-cmu__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button>
        </app-ui-notice>
      } @else if (catalog(); as c) {
        <p class="coverage-cmu__updated">{{ 'directory.coverage.updatedAt' | transloco: { date: (c.updatedAt | date: 'yyyy-MM-dd') } }}</p>
        @if (c.referenceDate) {
          <p class="coverage-cmu__reference">{{ 'directory.coverage.referenceDate' | transloco: { date: c.referenceDate } }}</p>
        }
        @if (c.source) {
          <p class="coverage-cmu__source">{{ 'directory.coverage.source' | transloco: { source: c.source } }}</p>
        }

        <h2>{{ 'directory.coverage.services' | transloco }}</h2>
        @if ((c.coveredServices ?? []).length === 0) {
          <p>{{ 'directory.coverage.servicesEmpty' | transloco }}</p>
        } @else {
          <ul class="coverage-cmu__services">
            @for (service of c.coveredServices; track service.code) {
              <li class="coverage-cmu__service">
                <span class="coverage-cmu__service-label">{{ service.label }}</span>
                <span class="coverage-cmu__share">{{ 'directory.coverage.patientShare' | transloco: { percent: percent(service.patientShareRate) } }}</span>
              </li>
            }
          </ul>
        }

        <h2>{{ 'directory.coverage.establishments' | transloco }}</h2>
        <p class="coverage-cmu__count">{{ 'directory.coverage.establishmentsCount' | transloco: { count: (c.conventionedEstablishmentIds ?? []).length } }}</p>
        @if (establishments().length > 0) {
          <ul class="coverage-cmu__establishments">
            @for (establishment of establishments(); track establishment.id) {
              <li><a class="coverage-cmu__establishment" [routerLink]="['/directory/establishments', establishment.id]">{{ establishment.name }}</a></li>
            }
          </ul>
        }
        <a mat-flat-button class="coverage-cmu__find" routerLink="/search" [queryParams]="{ acceptsCmu: true }">{{ 'directory.coverage.findCmu' | transloco }}</a>
      }
    </section>
  `,
  styles: `
    .coverage-cmu {
      max-inline-size: 48rem;
      margin: 0 auto;
    }

    .coverage-cmu__title {
      margin: 0 0 var(--hy-space-8);
      font-family: var(--hy-font-family-brand);
      font-weight: var(--hy-font-weight-bold);
      font-size: 2rem;
      color: var(--hy-color-text-primary);
    }

    .coverage-cmu__lead,
    .coverage-cmu__reference,
    .coverage-cmu__source,
    .coverage-cmu__updated {
      color: var(--hy-color-text-secondary);
    }

    .coverage-cmu__services,
    .coverage-cmu__establishments {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0 0 var(--hy-space-16);
      padding: 0;
      list-style: none;
    }

    .coverage-cmu__service {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      gap: var(--hy-space-12);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
    }

    .coverage-cmu__share {
      font-weight: var(--hy-font-weight-semibold);
    }

    .coverage-cmu__establishment {
      color: var(--hy-color-text-link);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CmuCoverageComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);

  protected readonly catalog = signal<CoverageCatalog | null>(null);
  protected readonly establishments = signal<ConventionedEstablishment[]>([]);
  protected readonly loading = signal(true);
  protected readonly missing = signal(false);
  protected readonly error = signal<string | null>(null);

  ngOnInit(): void {
    void this.load();
  }

  /** Part à la charge du patient en pourcentage entier (le contrat la donne de 0 à 1). */
  protected percent(rate: number): number {
    return Math.round(rate * 100);
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.missing.set(false);
    this.error.set(null);
    try {
      const catalog = await this.api.invoke(getCoverageCatalog, {});
      this.catalog.set(catalog);
      void this.nameEstablishments();
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 404 && (err.error as { code?: string }).code === 'compliance.coverage_catalog_missing') {
        this.missing.set(true);
      } else {
        this.error.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      this.loading.set(false);
    }
  }

  /**
   * Nomme les établissements conventionnés par la recherche publique (`acceptsCmu=true`, données réduites) au lieu d'une lecture de fiche par identifiant :
   * une requête par page (au plus ${MAX_SEARCH_PAGES}), arrêtée dès que ${MAX_NAMED} établissements sont nommés. Une erreur laisse le catalogue affiché sans noms.
   */
  private async nameEstablishments(): Promise<void> {
    const named: ConventionedEstablishment[] = [];
    try {
      for (let page = 1; page <= MAX_SEARCH_PAGES && named.length < MAX_NAMED; page++) {
        const result = await this.api.invoke(searchDirectory, { acceptsCmu: true, fields: 'id,displayName,commune', pageSize: SEARCH_PAGE_SIZE, page });
        for (const item of result.items) {
          if (item.kind === 'establishment' && item.id && item.displayName && named.length < MAX_NAMED) {
            named.push({ id: item.id, name: item.displayName });
          }
        }
        if (result.items.length === 0 || page * SEARCH_PAGE_SIZE >= result.totalCount) {
          break;
        }
      }
    } catch {
      // Les noms sont un confort : le catalogue reste affiché.
    }
    this.establishments.set(named);
  }
}
