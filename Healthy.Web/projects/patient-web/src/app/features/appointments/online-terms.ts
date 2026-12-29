import { BookingConditions } from '@healthy/shared/api';

/** Libellés du paiement en ligne annoncé avant la réservation : montant et sort de la somme en cas d'annulation (D10, RG-036). */
export interface OnlineTerms {
  amountKey: string;
  depositNote: boolean;
  fateKey: string;
  params: { amount: number | undefined; hours: number };
}

/** `null` quand le paiement en ligne n'est pas proposé : l'écran reste celui du paiement sur place. */
export function onlineTerms(conditions: BookingConditions): OnlineTerms | null {
  if (!conditions.paymentModes.includes('online')) {
    return null;
  }
  const deposit = conditions.onlineAmountKind === 'deposit';
  return {
    amountKey: deposit ? 'appointments.online.amountDeposit' : 'appointments.online.amountFull',
    depositNote: deposit,
    fateKey: conditions.lateCancellationRefund === 'retained' ? 'appointments.online.retained' : 'appointments.online.refunded',
    params: { amount: conditions.onlineAmountXof, hours: conditions.freeCancellationHours },
  };
}
