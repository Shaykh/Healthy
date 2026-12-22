import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { startWith } from 'rxjs';

import { AccountMenuComponent } from '@healthy/shared/auth';
import { EstablishmentSelectorComponent } from '@healthy/shared/establishment';
import { TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { AgendaScope } from '../../features/agenda/agenda-scope';
import { RouteBreadcrumbComponent } from '../breadcrumb/route-breadcrumb.component';

/** Coque de pro-portal : en-tête (logo Seneya, sélecteur d'établissement, compte, sélecteur de langue), fil d'Ariane, contenu de la route, pied de page. */
@Component({
  selector: 'hy-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslocoPipe, AccountMenuComponent, EstablishmentSelectorComponent, RouteBreadcrumbComponent],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent {
  private readonly transloco = inject(TranslocoService);
  protected readonly agendaScope = inject(AgendaScope);

  readonly activeLang = toSignal(
    this.transloco.langChanges$.pipe(startWith(this.transloco.getActiveLang())),
    { initialValue: this.transloco.getActiveLang() },
  );

  readonly year = new Date().getFullYear();

  onLangChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (value === 'en' || value === 'fr') {
      localStorage.setItem(TRANSLATION_STORAGE_LANG_KEY, value);
      this.transloco.setActiveLang(value);
      document.documentElement.lang = value;
    }
  }
}
