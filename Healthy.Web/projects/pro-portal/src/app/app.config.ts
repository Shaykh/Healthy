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

import { provideHealthyApi } from '@healthy/shared/api';
import { AUTH_CONFIG, AuthService } from '@healthy/shared/auth';
import { ActiveEstablishmentService, establishmentInterceptor, initEstablishmentContext } from '@healthy/shared/establishment';
import {
  authBearerInterceptor,
  correlationIdInterceptor,
  GATEWAY_CONFIG,
  gatewayBaseUrlInterceptor,
} from '@healthy/shared/http';
import { MAP_CONFIG } from '@healthy/shared/map';
import { provideAppTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';

import { environment } from '../environments/environment';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: GATEWAY_CONFIG, useFactory: () => environment },
    // Connexion Keycloak de l'application (D11) : l'objet `environment` est relu à chaque appel.
    { provide: AUTH_CONFIG, useFactory: () => environment.keycloak },
    provideHealthyApi(),
    { provide: MAP_CONFIG, useFactory: () => ({ tileUrl: environment.map.tileUrl, attribution: environment.map.attribution }) },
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
    provideAppInitializer(async () => {
      const auth = inject(AuthService);
      const active = inject(ActiveEstablishmentService);
      await auth.initKeycloak();
      // Établissement actif issu du claim `establishments` : aucun, automatique, ou à choisir dans le sélecteur (D11).
      initEstablishmentContext(auth, active);
    }),
    provideZonelessChangeDetection(),
    provideRouter(routes),
    // Contexte d'établissement (D10) : `X-Establishment-Id` sur les appels vers la Gateway quand un établissement est actif.
    provideHttpClient(
      withXhr(),
      withInterceptors([gatewayBaseUrlInterceptor, authBearerInterceptor, correlationIdInterceptor, establishmentInterceptor]),
    ),
  ],
};
