import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { environment } from '../../../environments/environment';
import { AuthService } from '../auth/auth.service';
import { CorrelationIdService } from './correlation-id.service';

/** URL absolue : schéma `http://` ou `https://` (insensible à la casse) ; `httpfoo/bar` reste un chemin relatif (AN-07-02). */
const ABSOLUTE_HTTP_URL = /^https?:\/\//i;

/** Prepends Gateway base URL for relative paths (e.g. `/api/v1/...`). */
export const gatewayBaseUrlInterceptor: HttpInterceptorFn = (req, next) => {
  const base = environment.gatewayUrl?.replace(/\/$/, '') ?? '';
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
