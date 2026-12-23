import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { EstablishmentSelectorComponent } from '@healthy/shared/establishment';
import { AgendaScope } from '../../features/agenda/agenda-scope';
import { RouteBreadcrumbComponent } from '../breadcrumb/route-breadcrumb.component';
import { UserMenuComponent } from '../user-menu/user-menu.component';

/**
 * Coque de pro-portal : en-tête (logo Seneya, navigation, sélecteur d'établissement, menu utilisateur qui regroupe identité, langue et déconnexion,
 * retour de recette de l'itération 15), fil d'Ariane, contenu de la route, pied de page.
 */
@Component({
  selector: 'hy-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslocoPipe, EstablishmentSelectorComponent, UserMenuComponent, RouteBreadcrumbComponent],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent {
  protected readonly agendaScope = inject(AgendaScope);

  readonly year = new Date().getFullYear();
}
