import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, EstablishmentSelectorComponent, hasEstablishmentRole } from '@healthy/shared/establishment';
import { NoticeComponent } from '@healthy/shared/ui';
import { AgendaScope } from '../../features/agenda/agenda-scope';
import { PAYMENT_ROLES } from '../../features/payments/payment-roles';
import { RouteBreadcrumbComponent } from '../breadcrumb/route-breadcrumb.component';
import { UserMenuComponent } from '../user-menu/user-menu.component';

/**
 * Coque de pro-portal : en-tête (logo Seneya, navigation, sélecteur d'établissement, menu utilisateur qui regroupe identité, langue et déconnexion,
 * retour de recette de l'itération 15), fil d'Ariane, contenu de la route, pied de page. Une session fermée par la plateforme (compte
 * passé en double authentification) est signalée sur tous les écrans, avec un bouton de reconnexion (itération 16).
 */
@Component({
  selector: 'hy-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatButtonModule,
    TranslocoPipe,
    EstablishmentSelectorComponent,
    NoticeComponent,
    UserMenuComponent,
    RouteBreadcrumbComponent,
  ],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent {
  protected readonly agendaScope = inject(AgendaScope);
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly active = inject(ActiveEstablishmentService);

  /** Lien « Paiements » (POL-162) ; sans Keycloak (développement), il est affiché. */
  protected readonly canSeePayments = computed(
    () => !this.auth.isKeycloakEnabled() || hasEstablishmentRole(this.auth.establishments(), this.active.establishmentId(), PAYMENT_ROLES),
  );

  readonly year = new Date().getFullYear();

  /** Connexion demandée par la personne (jamais automatique), avec retour sur la page en cours. */
  protected signInAgain(): void {
    this.auth.login(this.router.url);
  }
}
