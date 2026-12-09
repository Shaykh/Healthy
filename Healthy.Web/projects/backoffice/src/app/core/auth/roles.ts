/**
 * Keycloak realm / client role names — aligned with
 * Healthy.Shared.Infrastructure.Authorization.Roles (JWT claim values).
 */
export const Roles = {
  Admin: 'admin',
  User: 'user',
  Doctor: 'doctor',
  Nurse: 'nurse',
  Receptionist: 'receptionist',
  BillingStaff: 'billing_staff',
  /** Rôles de plateforme du realm `professionals` (claim `platform_roles`, POL-190 à POL-193). */
  Verifier: 'verifier',
  PlatformAdmin: 'platform_admin',
  Support: 'support',
} as const;
