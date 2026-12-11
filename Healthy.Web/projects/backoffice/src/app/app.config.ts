import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideZonelessChangeDetection,
} from '@angular/core';
import { MAT_ICON_DEFAULT_OPTIONS } from '@angular/material/icon';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';

import { provideHealthyApi } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import {
  authBearerInterceptor,
  correlationIdInterceptor,
  GATEWAY_CONFIG,
  gatewayBaseUrlInterceptor,
} from '@healthy/shared/http';
import { provideAppTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';

import { environment } from '../environments/environment';
import { provideBackofficeAuth } from './core/auth/auth-providers';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    { provide: GATEWAY_CONFIG, useFactory: () => environment },
    // Client d'API généré (écrans de l'itération 12) : URL racine = Gateway ; sans lui, https://api.healthy.ci du contrat.
    provideHealthyApi(),
    ...provideBackofficeAuth(),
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
    provideHttpClient(
      withXhr(),
      withInterceptors([
        gatewayBaseUrlInterceptor,
        authBearerInterceptor,
        correlationIdInterceptor,
      ]),
    ),
    // Icônes Angular Material : police Material Symbols auto-hébergée (D20), jeu « rounded » de la charte (D3).
    { provide: MAT_ICON_DEFAULT_OPTIONS, useValue: { fontSet: 'material-symbols-rounded' } },
  ],
};
