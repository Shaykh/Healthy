import { Roles } from './roles';

/**
 * Policy names — aligned with Healthy.Shared.Infrastructure.Authorization.Policies.
 * Each policy is satisfied if the user has at least one of the listed roles
 * (same semantics as ASP.NET RequireRole(...)).
 */
export const Policies = {
  RequireAdmin: 'RequireAdmin',
  RequireDoctorOrNurse: 'RequireDoctorOrNurse',
  RequireBillingStaff: 'RequireBillingStaff',
  RequireReceptionistOrAbove: 'RequireReceptionistOrAbove',
  RequireMedicalRecords: 'RequireMedicalRecords',
  RequireStaffMember: 'RequireStaffMember',
} as const;

export type PolicyName = (typeof Policies)[keyof typeof Policies];

/** Roles that satisfy each policy (OR). */
export const POLICY_REQUIRED_ROLES: Record<PolicyName, readonly string[]> = {
  [Policies.RequireAdmin]: [Roles.Admin],
  [Policies.RequireDoctorOrNurse]: [Roles.Doctor, Roles.Nurse],
  [Policies.RequireBillingStaff]: [Roles.Admin, Roles.BillingStaff],
  [Policies.RequireReceptionistOrAbove]: [
    Roles.Admin,
    Roles.Doctor,
    Roles.Nurse,
    Roles.Receptionist,
  ],
  [Policies.RequireMedicalRecords]: [Roles.Admin, Roles.Doctor, Roles.Nurse],
  [Policies.RequireStaffMember]: [
    Roles.Admin,
    Roles.Doctor,
    Roles.Nurse,
    Roles.Receptionist,
    Roles.BillingStaff,
  ],
};
