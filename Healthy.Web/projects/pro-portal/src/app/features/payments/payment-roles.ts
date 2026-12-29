import { ESTABLISHMENT_ADMIN_ROLE } from '@healthy/shared/establishment';

/** Rôles de l'établissement qui consultent et remboursent les paiements (POL-162). */
export const PAYMENT_ROLES: readonly string[] = [ESTABLISHMENT_ADMIN_ROLE, 'establishment_billing'];
