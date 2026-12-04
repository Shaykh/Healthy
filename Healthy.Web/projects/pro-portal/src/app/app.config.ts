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

import { establishmentInterceptor } from '@healthy/shared/establishment';
import { correlationIdInterceptor, GATEWAY_CONFIG, gatewayBaseUrlInterceptor } from '@healthy/shared/http';
import { provideAppTransloco, TRANSLATION_STORAGE_LANG_KEY } from '@healthy/shared/i18n';

import { environment } from '../environments/environment';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: GATEWAY_CONFIG, useFactory: () => environment },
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
    provideZonelessChangeDetection(),
    provideRouter(routes),
    // Contexte d'établissement (D10) : `X-Establishment-Id` sur les appels vers la Gateway quand un établissement est actif.
    provideHttpClient(withXhr(), withInterceptors([gatewayBaseUrlInterceptor, correlationIdInterceptor, establishmentInterceptor])),
  ],
};
