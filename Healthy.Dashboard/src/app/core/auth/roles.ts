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
} as const;
