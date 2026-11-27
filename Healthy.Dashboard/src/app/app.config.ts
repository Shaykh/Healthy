import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideZoneChangeDetection,
} from '@angular/core';
import { MAT_ICON_DEFAULT_OPTIONS } from '@angular/material/icon';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { provideRouter } from '@angular/router';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import { TranslocoService } from '@jsverse/transloco';
import Aura from '@primeuix/themes/aura';
import { providePrimeNG } from 'primeng/config';
import { ConfirmationService, MessageService } from 'primeng/api';

import { AuthService } from './core/auth/auth.service';
import {
  authBearerInterceptor,
  correlationIdInterceptor,
  gatewayBaseUrlInterceptor,
} from './core/http/http-interceptors';
import {
  provideAppTransloco,
  TRANSLATION_STORAGE_LANG_KEY,
} from './core/i18n/transloco-app.config';
import { routes } from './app.routes';
import { TranslocoPaginatorIntl } from './shared/ui/transloco-paginator-intl';

export const appConfig: ApplicationConfig = {
  providers: [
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
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideAnimationsAsync(),
    providePrimeNG({
      theme: {
        preset: Aura,
      },
    }),
    provideRouter(routes),
    provideHttpClient(
      withInterceptors([
        gatewayBaseUrlInterceptor,
        authBearerInterceptor,
        correlationIdInterceptor,
      ]),
    ),
    MessageService,
    ConfirmationService,
    // Icônes Angular Material : police Material Symbols auto-hébergée (D20), jeu « outlined » par défaut.
    { provide: MAT_ICON_DEFAULT_OPTIONS, useValue: { fontSet: 'material-symbols-outlined' } },
    // Libellés du paginateur Material traduits par Transloco.
    { provide: MatPaginatorIntl, useClass: TranslocoPaginatorIntl },
  ],
};
