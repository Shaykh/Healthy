import { establishmentRoleGuard, ESTABLISHMENT_ADMIN_ROLE } from './establishment-role.guard';

/**
 * Garde des écrans réservés à l'`establishment_admin` de l'établissement actif (membres, paramètres, D16) : cas particulier
 * de `establishmentRoleGuard` ; renvoie vers « Mon établissement » sans ce rôle, laisse passer sans Keycloak.
 */
export const establishmentAdminGuard = establishmentRoleGuard([ESTABLISHMENT_ADMIN_ROLE]);
