import type { PaymentStatus, Refund } from '@healthy/shared/api';
import { abidjanDateLong, abidjanTime, type Severity } from '@healthy/shared/ui';

export { formatXof } from '@healthy/shared/ui';

/** Date et heure d'Abidjan (RG-048). */
export function formatInstant(iso: string, lang: string): string {
  return `${abidjanDateLong(iso, lang)}, ${abidjanTime(iso, lang)}`;
}

const PAYMENT_SEVERITY: Record<PaymentStatus, Severity> = {
  initiated: 'warning',
  pending: 'warning',
  succeeded: 'success',
  failed: 'danger',
  refunded: 'neutral',
};

export const paymentSeverity = (status: PaymentStatus): Severity => PAYMENT_SEVERITY[status] ?? 'neutral';

export const refundSeverity = (status: Refund['status']): Severity => (status === 'succeeded' ? 'success' : status === 'failed' ? 'danger' : 'info');
