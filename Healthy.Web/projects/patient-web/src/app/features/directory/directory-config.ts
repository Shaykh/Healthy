import { InjectionToken } from '@angular/core';

import { environment } from '../../../environments/environment';
import { DirectoryEnvironmentConfig } from '../../../environments/environment.model';

/** Itinéraire en ligne et lien de partage (D11), de la configuration d'exécution ; remplaçable dans les tests. */
export const DIRECTORY_CONFIG = new InjectionToken<Pick<DirectoryEnvironmentConfig, 'directionsUrl' | 'publicBaseUrl'>>('DIRECTORY_CONFIG', {
  providedIn: 'root',
  factory: () => environment.directory,
});
