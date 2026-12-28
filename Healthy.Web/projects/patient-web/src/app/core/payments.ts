import { Payment } from '@healthy/shared/api';
import { Severity } from '@healthy/shared/ui';

const SEVERITIES: Readonly<Record<Payment['status'], Severity>> = {
  initiated: 'info',
  pending: 'info',
  succeeded: 'success',
  failed: 'danger',
  refunded: 'neutral',
};

/** Sévérité du badge d'un statut de paiement ; le mot reste `ui.paymentStatus.<statut>`. */
export const paymentSeverity = (status: Payment['status']): Severity => SEVERITIES[status];

/** Transaction encore en cours chez l'agrégateur. */
export const isOpen = (payment: Payment): boolean => payment.status === 'initiated' || payment.status === 'pending';

/** Transaction encaissée, remboursée ou non. */
export const isCollected = (payment: Payment): boolean => payment.status === 'succeeded' || payment.status === 'refunded';
