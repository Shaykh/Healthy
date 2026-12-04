import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { ABSOLUTE_HTTP_URL, GATEWAY_CONFIG } from '@healthy/shared/http';

import { ActiveEstablishmentService } from './active-establishment.service';

/** En-tête du contrat : établissement actif, validé par la Gateway. */
export const ESTABLISHMENT_HEADER = 'X-Establishment-Id';

/**
 * Ajoute `X-Establishment-Id` aux requêtes vers la Gateway quand un établissement est actif (D10).
 * Une requête est « vers la Gateway » si son URL commence par l'URL de la Gateway, ou, quand celle-ci est vide
 * (même origine), si l'URL est relative. Aucun en-tête vers une autre origine. À placer après
 * `gatewayBaseUrlInterceptor`, qui rend les URL absolues.
 */
export const establishmentInterceptor: HttpInterceptorFn = (req, next) => {
  const establishmentId = inject(ActiveEstablishmentService).establishmentId();
  if (!establishmentId) {
    return next(req);
  }
  const base = inject(GATEWAY_CONFIG).gatewayUrl?.replace(/\/$/, '') ?? '';
  const toGateway = base
    ? req.url === base || req.url.startsWith(`${base}/`)
    : !ABSOLUTE_HTTP_URL.test(req.url);
  return toGateway ? next(req.clone({ setHeaders: { [ESTABLISHMENT_HEADER]: establishmentId } })) : next(req);
};
