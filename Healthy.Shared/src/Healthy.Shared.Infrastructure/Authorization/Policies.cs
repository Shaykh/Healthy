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

    /// <summary>
    /// Personnel (admin, doctor, nurse, receptionist, billing_staff) : réservée aux contrôleurs qui exposent des données de patients
    /// sans être propres à un métier (POL-006, itération 03). Exclut le rôle <c>user</c>.
    /// </summary>
    public const string RequireStaffMember = "RequireStaffMember";
}
