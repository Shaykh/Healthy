import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';

import { AuthService } from '@healthy/shared/auth';

import { ActiveEstablishmentService } from './active-establishment.service';

/**
 * Sélecteur d'établissement de la coque (D11), alimenté par le claim `establishments` : rien sans établissement, l'établissement
 * seul affiché sans choix s'il n'y en a qu'un, une liste de choix sinon. Le choix est mémorisé par `ActiveEstablishmentService`,
 * dont `establishmentInterceptor` transmet l'identifiant dans `X-Establishment-Id`.
 */
@Component({
  selector: 'app-establishment-selector',
  imports: [TranslocoPipe],
  templateUrl: './establishment-selector.component.html',
  styleUrl: './establishment-selector.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EstablishmentSelectorComponent {
  protected readonly memberships = inject(AuthService).establishments;
  protected readonly active = inject(ActiveEstablishmentService);

  protected onChange(event: Event): void {
    this.active.set((event.target as HTMLSelectElement).value);
  }
}
