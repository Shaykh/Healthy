import { DestroyRef, Injectable, Provider, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { TranslocoService } from '@jsverse/transloco';
import { EMPTY, catchError, switchMap } from 'rxjs';

/**
 * Libellés du paginateur Angular Material traduits par Transloco (FR/EN) ; recalculés à chaque changement de langue
 * (une fois les traductions chargées), puis diffusés par `changes`.
 */
@Injectable()
export class TranslocoPaginatorIntl extends MatPaginatorIntl {
  private readonly transloco = inject(TranslocoService);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    super();
    // Fournie au niveau du composant : l'abonnement au flux de langue (qui ne se termine jamais) est libéré avec lui.
    // Un échec de chargement est absorbé dans le switchMap : les libellés restent ceux de la langue précédente
    // et le flux continue de suivre les changements de langue suivants.
    this.transloco.langChanges$
      .pipe(
        switchMap((lang) => this.transloco.load(lang).pipe(catchError(() => EMPTY))),
        takeUntilDestroyed(this.destroyRef),
      )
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
