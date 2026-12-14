import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { AuthService } from '@healthy/shared/auth';

import { PatientSession } from '../../core/patient-session';

/**
 * Page d'accueil. Une fois connecté, tant que l'inscription n'est pas terminée (profil, puis consentements d'inscription), elle
 * rappelle « compte créé, inscription à terminer » et renvoie à l'étape à jouer (D4, D11).
 */
@Component({
  selector: 'hy-home',
  imports: [RouterLink, TranslocoPipe],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomeComponent {
  protected readonly auth = inject(AuthService);
  protected readonly session = inject(PatientSession);
}
