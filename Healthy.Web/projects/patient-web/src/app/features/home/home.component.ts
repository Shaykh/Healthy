import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';

import { AuthService } from '@healthy/shared/auth';

/**
 * Page d'accueil. Une fois connecté, elle rappelle « compte créé, profil à compléter » (D17) : le profil patient, son âge
 * minimal et le consentement initial arrivent à l'itération 13 (`updateMyPatientProfile`, `grantConsent`).
 */
@Component({
  selector: 'hy-home',
  imports: [TranslocoPipe],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomeComponent {
  protected readonly auth = inject(AuthService);
}
