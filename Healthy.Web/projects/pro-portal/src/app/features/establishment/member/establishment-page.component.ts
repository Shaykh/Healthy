import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';

import { AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, ESTABLISHMENT_ADMIN_ROLE } from '@healthy/shared/establishment';

import { EstablishmentComponent } from '../establishment.component';
import { EstablishmentMemberComponent } from './establishment-member.component';

/**
 * Page « Mon établissement » (RCT-12-15) : un membre de l'établissement actif sans le rôle `establishment_admin` voit la vue de
 * membre, qui n'appelle aucune route réservée à l'administrateur (POL-111) ; sinon (administrateur, aucun établissement,
 * établissement hors du jeton, Keycloak désactivé), la vue existante. Le choix suit le sélecteur sans navigation.
 */
@Component({
  selector: 'hy-establishment-page',
  imports: [EstablishmentComponent, EstablishmentMemberComponent],
  template: `
    @if (memberOnly()) {
      <hy-establishment-member />
    } @else {
      <hy-establishment />
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EstablishmentPageComponent {
  private readonly auth = inject(AuthService);
  private readonly active = inject(ActiveEstablishmentService);

  protected readonly memberOnly = computed(() => {
    if (!this.auth.isKeycloakEnabled()) {
      return false;
    }
    const activeId = this.active.establishmentId();
    const membership = this.auth.establishments().find((m) => m.id === activeId);
    return !!membership && !membership.roles.includes(ESTABLISHMENT_ADMIN_ROLE);
  });
}
