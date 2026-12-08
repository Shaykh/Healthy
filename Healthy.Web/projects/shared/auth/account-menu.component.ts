import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';

import { AuthService } from './auth.service';

/**
 * Menu de compte de la coque : nom de l'utilisateur et déconnexion quand une session est ouverte, bouton de connexion sinon.
 * N'affiche rien quand Keycloak est désactivé (développement sans fournisseur d'identité).
 */
@Component({
  selector: 'app-account-menu',
  imports: [TranslocoPipe],
  templateUrl: './account-menu.component.html',
  styleUrl: './account-menu.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountMenuComponent {
  protected readonly auth = inject(AuthService);
}
