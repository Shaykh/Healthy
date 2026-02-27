namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Role names as they appear in the JWT (Keycloak realm roles).
/// Use with [Authorize(Roles = Roles.Admin)] or RequireRole(Roles.Doctor).
/// </summary>
public static class Roles
{
    public const string Admin = "admin";
    public const string User = "user";
    public const string Doctor = "doctor";
    public const string Nurse = "nurse";
    public const string Receptionist = "receptionist";
    public const string BillingStaff = "billing_staff";
}
