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
import { AUTH_CONFIG, AUTH_SESSION_END, AuthService } from '@healthy/shared/auth';
import {
  authBearerInterceptor,
  correlationIdInterceptor,
  GATEWAY_CONFIG,
  gatewayBaseUrlInterceptor,
} from '@healthy/shared/http';
import { provideAppTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';
import { MAP_CONFIG } from '@healthy/shared/map';

import { environment } from '../environments/environment';
import { routes } from './app.routes';
import { clearBookingStorage } from './core/booking-storage';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: GATEWAY_CONFIG, useFactory: () => environment },
    // Client d'API généré : URL racine = Gateway de `env.js` (sans lui, https://api.healthy.ci d'openapi.yaml, ANO-13-001).
    provideHealthyApi(),
    // Connexion Keycloak de l'application (D11) : l'objet `environment` est relu à chaque appel.
    { provide: AUTH_CONFIG, useFactory: () => environment.keycloak },
    // Tuiles de carte : URL et attribution de la configuration d'exécution (D12).
    { provide: MAP_CONFIG, useFactory: () => ({ tileUrl: environment.directory.tileUrl, attribution: environment.directory.attribution }) },
    // Rien d'une réservation interrompue ne survit à la session (condition de production n° 9).
    { provide: AUTH_SESSION_END, useValue: clearBookingStorage, multi: true },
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
