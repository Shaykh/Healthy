namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Noms des politiques d'autorisation (RBAC).
/// </summary>
public static class Policies
{
    /// <summary>Rôle <c>admin</c> uniquement (POL-001).</summary>
    public const string RequireAdmin = "RequireAdmin";
    /// <summary>Rôles <c>doctor</c> ou <c>nurse</c> (POL-002).</summary>
    public const string RequireDoctorOrNurse = "RequireDoctorOrNurse";
    /// <summary>Rôles <c>admin</c> ou <c>billing_staff</c> (POL-003).</summary>
    public const string RequireBillingStaff = "RequireBillingStaff";
    /// <summary>Rôles <c>admin</c>, <c>doctor</c>, <c>nurse</c> ou <c>receptionist</c> ; exclut <c>billing_staff</c> (POL-004).</summary>
    public const string RequireReceptionistOrAbove = "RequireReceptionistOrAbove";
    /// <summary>Rôles <c>admin</c>, <c>doctor</c> ou <c>nurse</c> (POL-005).</summary>
    public const string RequireMedicalRecords = "RequireMedicalRecords";

    /// <summary>
    /// Personnel (admin, doctor, nurse, receptionist, billing_staff) : réservée aux contrôleurs qui exposent des données de patients
    /// sans être propres à un métier (POL-006, itération 03). Exclut le rôle <c>user</c>.
    /// </summary>
    public const string RequireStaffMember = "RequireStaffMember";
}
