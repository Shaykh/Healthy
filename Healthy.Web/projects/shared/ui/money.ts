import { inject, Pipe, PipeTransform } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

/** Montant en francs CFA, sans décimale, avec le séparateur de milliers de la langue ; vide sans montant. Affiché « FCFA » partout. */
export function formatXof(amount: number | undefined, lang: string): string {
  return amount === undefined || amount === null ? '' : `${new Intl.NumberFormat(lang, { maximumFractionDigits: 0 }).format(amount)}\u00a0FCFA`;
}

/** `formatXof` dans la langue active ; impur pour suivre le changement de langue. */
@Pipe({ name: 'xof', pure: false })
export class XofPipe implements PipeTransform {
  private readonly transloco = inject(TranslocoService);

  transform(amount: number | undefined): string {
    return formatXof(amount, this.transloco.getActiveLang());
  }
}
