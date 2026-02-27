namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Authorization policy names for RBAC.
/// </summary>
public static class Policies
{
    public const string RequireAdmin = "RequireAdmin";
    public const string RequireDoctorOrNurse = "RequireDoctorOrNurse";
    public const string RequireBillingStaff = "RequireBillingStaff";
    public const string RequireReceptionistOrAbove = "RequireReceptionistOrAbove";
    public const string RequireMedicalRecords = "RequireMedicalRecords";
}
