import { Injectable, Provider, inject } from '@angular/core';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { TranslocoService } from '@jsverse/transloco';
import { switchMap } from 'rxjs';

/**
 * Libellés du paginateur Angular Material traduits par Transloco (FR/EN) ; recalculés à chaque changement de langue
 * (une fois les traductions chargées), puis diffusés par `changes`.
 */
@Injectable()
export class TranslocoPaginatorIntl extends MatPaginatorIntl {
  private readonly transloco = inject(TranslocoService);

  constructor() {
    super();
    this.transloco.langChanges$
      .pipe(switchMap((lang) => this.transloco.load(lang)))
      .subscribe(() => {
        this.translateLabels();
        this.changes.next();
      });
  }

  private translateLabels(): void {
    const t = (key: string): string => this.transloco.translate(`ui.paginator.${key}`);
    this.itemsPerPageLabel = t('itemsPerPage');
    this.nextPageLabel = t('nextPage');
    this.previousPageLabel = t('previousPage');
    this.firstPageLabel = t('firstPage');
    this.lastPageLabel = t('lastPage');
    this.getRangeLabel = (page: number, pageSize: number, length: number): string => {
      if (length === 0) {
        return this.transloco.translate('ui.paginator.rangeEmpty');
      }
      const start = page * pageSize + 1;
      const end = Math.min((page + 1) * pageSize, length);
      return this.transloco.translate('ui.paginator.range', { start, end, length });
    };
  }
}

/**
 * Fournisseur du paginateur traduit. À déclarer dans `providers` des composants qui affichent un `mat-paginator`
 * (et non globalement : l'import dans `app.config.ts` rattacherait le paginateur, le sélecteur et la superposition CDK
 * au bundle initial).
 */
export const PAGINATOR_INTL_PROVIDER: Provider = {
  provide: MatPaginatorIntl,
  useClass: TranslocoPaginatorIntl,
};
