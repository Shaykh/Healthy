import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';

import { AuthService } from '@healthy/shared/auth';

import { ActiveEstablishmentService } from './active-establishment.service';
import { EstablishmentNamesService } from './establishment-names.service';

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
  protected readonly names = inject(EstablishmentNamesService);

  constructor() {
    // Les noms viennent de `getMyEstablishments` (D16) ; rechargés quand le claim change (création, invitation acceptée).
    effect(() => {
      if (this.memberships().length > 0) {
        void this.names.load();
      }
    });
  }

  protected onChange(event: Event): void {
    this.active.set((event.target as HTMLSelectElement).value);
  }
}
