import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';

import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import {
  authBearerInterceptor,
  correlationIdInterceptor,
  GATEWAY_CONFIG,
  gatewayBaseUrlInterceptor,
} from '@healthy/shared/http';
import { provideAppTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';

import { environment } from '../environments/environment';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: GATEWAY_CONFIG, useFactory: () => environment },
    // Connexion Keycloak de l'application (D11) : l'objet `environment` est relu à chaque appel.
    { provide: AUTH_CONFIG, useFactory: () => environment.keycloak },
    provideAppTransloco(),
    provideAppInitializer(() => {
      const transloco = inject(TranslocoService);
      const saved = localStorage.getItem(TRANSLATION_STORAGE_LANG_KEY);
      if (saved === 'en' || saved === 'fr') {
        transloco.setActiveLang(saved);
      }
      document.documentElement.lang = transloco.getActiveLang();
      return Promise.resolve();
    }),
    provideAppInitializer(() => inject(AuthService).initKeycloak()),
    provideZonelessChangeDetection(),
    provideRouter(routes),
    // Pas d'établissement actif côté patient : `establishmentInterceptor` n'est pas enregistré (D10).
    provideHttpClient(withXhr(), withInterceptors([gatewayBaseUrlInterceptor, authBearerInterceptor, correlationIdInterceptor])),
  ],
};
