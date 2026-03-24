import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, provideZoneChangeDetection } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import Aura from '@primeuix/themes/aura';
import { providePrimeNG } from 'primeng/config';
import { ConfirmationService, MessageService } from 'primeng/api';

import {
  authBearerInterceptor,
  correlationIdInterceptor,
  gatewayBaseUrlInterceptor,
} from './core/http/http-interceptors';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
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
  ],
};
