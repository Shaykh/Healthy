import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from '@healthy/shared/auth';
import { from, switchMap } from 'rxjs';

import { CorrelationIdService } from './correlation-id.service';
import { ABSOLUTE_HTTP_URL, GATEWAY_CONFIG } from './gateway-config';

/** Préfixe par l'URL de la Gateway les chemins relatifs (par exemple `/api/v1/...`) ; une URL absolue (`http://` ou `https://`) est laissée telle quelle. */
export const gatewayBaseUrlInterceptor: HttpInterceptorFn = (req, next) => {
  const base = inject(GATEWAY_CONFIG).gatewayUrl?.replace(/\/$/, '') ?? '';
  if (base && !ABSOLUTE_HTTP_URL.test(req.url)) {
    const path = req.url.startsWith('/') ? req.url : `/${req.url}`;
    return next(req.clone({ url: `${base}${path}` }));
  }
  return next(req);
};

export const correlationIdInterceptor: HttpInterceptorFn = (req, next) => {
  const correlation = inject(CorrelationIdService).getId();
  return next(
    req.clone({
      setHeaders: { 'X-Correlation-ID': correlation },
    }),
  );
};

/**
 * Ajoute `Authorization: Bearer` avec un jeton d'accès valable, renouvelé au besoin avant l'envoi
 * (`AuthService.getValidAccessToken`) : un jeton expiré n'est jamais envoyé tant que la session Keycloak est active.
 */
export const authBearerInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  return from(auth.getValidAccessToken()).pipe(
    switchMap((token) =>
      next(token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req),
    ),
  );
};
