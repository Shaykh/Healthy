import { Payment, PaymentStatus, Refund } from '@healthy/shared/api';
import type { Severity } from '@healthy/shared/ui';

export { formatXof } from '@healthy/shared/ui';

const PAYMENT_SEVERITY: Record<PaymentStatus, Severity> = {
  initiated: 'warning',
  pending: 'warning',
  succeeded: 'success',
  failed: 'danger',
  refunded: 'neutral',
};

export const paymentSeverity = (status: PaymentStatus): Severity => PAYMENT_SEVERITY[status] ?? 'neutral';

export const refundSeverity = (status: Refund['status']): Severity => (status === 'succeeded' ? 'success' : status === 'failed' ? 'danger' : 'info');

/** Reste remboursable : montant payé moins les remboursements non échoués (RG-072). */
export function refundableXof(payment: Payment): number {
  const reserved = payment.refunds.filter((r) => r.status !== 'failed').reduce((sum, r) => sum + r.amountXof, 0);
  return Math.max(0, payment.amountXof - reserved);
}

/**
 * Le remboursement manuel est proposé pour un paiement encaissé avec un reste : réussi, ou échoué puis encaissé tardivement (R2),
 * ce que révèle la présence d'un remboursement. Le serveur reste l'autorité (`payment.not_refundable`).
 */
export function canRefund(payment: Payment): boolean {
  const collected = payment.status === 'succeeded' || (payment.status === 'failed' && payment.refunds.length > 0);
  return collected && refundableXof(payment) > 0;
}
