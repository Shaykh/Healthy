import { inject, Injectable } from '@angular/core';

import {
  Api,
  getPlatformPayment,
  listPlatformPayments,
  supportGetEstablishments,
  type PagedPlatformPayments,
  type PaymentAlert,
  type PaymentStatus,
  type PlatformPaymentDetail,
} from '@healthy/shared/api';

export const PAGE_SIZE = 20;

export interface PlatformPaymentFilters {
  alert?: PaymentAlert;
  status?: PaymentStatus;
  from?: string;
  to?: string;
}

/** Supervision des paiements (US-069, POL-192) : lectures seules, sans nom de patient ; chaque détail lu est journalisé par le serveur. */
@Injectable({ providedIn: 'root' })
export class PlatformPaymentsService {
  private readonly api = inject(Api);

  list(page: number, filters: PlatformPaymentFilters): Promise<PagedPlatformPayments> {
    return this.api.invoke(listPlatformPayments, { page, pageSize: PAGE_SIZE, ...filters });
  }

  get(paymentId: string): Promise<PlatformPaymentDetail> {
    return this.api.invoke(getPlatformPayment, { paymentId });
  }

  /** Noms des établissements par identifiant ; sans réponse, les écrans montrent l'identifiant. */
  async establishmentNames(ids: readonly string[]): Promise<Record<string, string>> {
    const distinct = [...new Set(ids)];
    if (distinct.length === 0) {
      return {};
    }
    try {
      const establishments = await this.api.invoke(supportGetEstablishments, { ids: distinct });
      return Object.fromEntries(establishments.map((e) => [e.id, e.name]));
    } catch {
      return {};
    }
  }
}
