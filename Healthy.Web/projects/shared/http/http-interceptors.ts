import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from '@healthy/shared/auth';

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

export const authBearerInterceptor: HttpInterceptorFn = (req, next) => {
  const token = inject(AuthService).getAccessToken();
  if (!token) {
    return next(req);
  }
  return next(
    req.clone({
      setHeaders: { Authorization: `Bearer ${token}` },
    }),
  );
};
