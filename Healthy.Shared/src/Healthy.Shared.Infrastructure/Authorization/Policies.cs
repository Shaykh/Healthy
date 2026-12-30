namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Noms des politiques d'autorisation (RBAC). Deux familles : les politiques héritées (POL-001 à POL-006, <c>docs/SECURITE.md</c>), nommées par leur usage,
/// et le catalogue de la plateforme (POL-100 à POL-193, <c>docs/cadrage/HEALTHY-Securite.md</c> § 4) dont <b>la valeur de chaque constante est l'identifiant</b>
/// repris par <c>x-policy</c> dans <c>openapi.yaml</c> (D8, itération 11).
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

    // Catalogue de la plateforme (sécurité § 4). « Établissement » : rôle détenu dans l'établissement actif.

    /// <summary>POL-100 <c>Public</c> : anonyme autorisé (annuaire, créneaux, référentiels).</summary>
    public const string Public = "POL-100";
    /// <summary>POL-101 <c>ProviderWebhook</c> : anonyme, signature obligatoire (le filtre de signature arrive à l'itération 17).</summary>
    public const string ProviderWebhook = "POL-101";
    /// <summary>POL-102 <c>AuthenticatedSelf</c> : tout utilisateur authentifié ; condition ABAC <c>self</c> dans le handler.</summary>
    public const string AuthenticatedSelf = "POL-102";
    /// <summary>POL-110 <c>CreateEstablishment</c> : rôle <c>professional</c>.</summary>
    public const string CreateEstablishment = "POL-110";
    /// <summary>POL-111 <c>ManageEstablishment</c> : établissement, <c>establishment_admin</c>.</summary>
    public const string ManageEstablishment = "POL-111";
    /// <summary>POL-120 <c>PatientSelf</c> : rôle <c>patient</c> ; ABAC <c>self-or-guardian</c>.</summary>
    public const string PatientSelf = "POL-120";
    /// <summary>POL-130 <c>ReadEstablishmentPatients</c> : établissement, <c>practitioner</c>, <c>replacement</c>, <c>secretary</c>, <c>reception</c>.</summary>
    public const string ReadEstablishmentPatients = "POL-130";
    /// <summary>POL-131 <c>RegisterEstablishmentPatient</c> : établissement, <c>secretary</c>, <c>reception</c>.</summary>
    public const string RegisterEstablishmentPatient = "POL-131";
    /// <summary>POL-140 <c>ProfessionalSelf</c> : rôle <c>professional</c> ; ABAC <c>self</c>.</summary>
    public const string ProfessionalSelf = "POL-140";
    /// <summary>POL-141 <c>ManageActs</c> : établissement, <c>practitioner</c>, <c>establishment_admin</c>.</summary>
    public const string ManageActs = "POL-141";
    /// <summary>POL-150 <c>BookAppointment</c> : <c>patient</c> ou établissement (<c>secretary</c>, <c>reception</c>).</summary>
    public const string BookAppointment = "POL-150";
    /// <summary>POL-151 <c>ReadAppointment</c> : <c>patient</c> ou établissement (<c>practitioner</c>, <c>replacement</c>, <c>secretary</c>, <c>reception</c>, <c>establishment_admin</c>).</summary>
    public const string ReadAppointment = "POL-151";
    /// <summary>POL-152 <c>ChangeAppointment</c> : <c>patient</c> ou établissement (<c>practitioner</c>, <c>replacement</c>, <c>secretary</c>, <c>reception</c>).</summary>
    public const string ChangeAppointment = "POL-152";
    /// <summary>POL-153 <c>ReadAgenda</c> : établissement, <c>practitioner</c>, <c>replacement</c>, <c>secretary</c>, <c>reception</c>, <c>establishment_admin</c>.</summary>
    public const string ReadAgenda = "POL-153";
    /// <summary>POL-154 <c>ManageAvailability</c> : établissement, <c>practitioner</c>, <c>secretary</c>, <c>establishment_admin</c>.</summary>
    public const string ManageAvailability = "POL-154";
    /// <summary>POL-155 <c>ManageReception</c> : établissement, <c>reception</c>, <c>secretary</c>.</summary>
    public const string ManageReception = "POL-155";
    /// <summary>POL-156 <c>ConductAppointment</c> : établissement, <c>practitioner</c>, <c>replacement</c>.</summary>
    public const string ConductAppointment = "POL-156";
    /// <summary>POL-157 <c>DeclareNoShow</c> : établissement, <c>practitioner</c>, <c>replacement</c> (leur agenda), <c>reception</c>, <c>secretary</c>. Politique enregistrée avec la route (itération 18, Task 5).</summary>
    public const string DeclareNoShow = "POL-157";
    /// <summary>POL-160 <c>PayAppointment</c> : rôle <c>patient</c>.</summary>
    public const string PayAppointment = "POL-160";
    /// <summary>POL-161 <c>ReadPayment</c> : <c>patient</c> ou établissement (<c>establishment_billing</c>, <c>establishment_admin</c>).</summary>
    public const string ReadPayment = "POL-161";
    /// <summary>POL-162 <c>ManagePayments</c> : établissement, <c>establishment_billing</c>, <c>establishment_admin</c>.</summary>
    public const string ManagePayments = "POL-162";
    /// <summary>POL-170 <c>ManageBilling</c> : établissement, <c>establishment_billing</c>, <c>reception</c>, <c>establishment_admin</c>.</summary>
    public const string ManageBilling = "POL-170";
    /// <summary>POL-190 <c>VerifyAccounts</c> : <c>verifier</c>, <c>platform_admin</c>.</summary>
    public const string VerifyAccounts = "POL-190";
    /// <summary>POL-191 <c>ReadVerificationDocument</c> : <c>verifier</c>, <c>platform_admin</c> ou <c>professional</c> (ABAC <c>self</c>).</summary>
    public const string ReadVerificationDocument = "POL-191";
    /// <summary>POL-192 <c>AdministerPlatform</c> : <c>platform_admin</c>.</summary>
    public const string AdministerPlatform = "POL-192";
    /// <summary>POL-193 <c>SupportAccounts</c> : <c>support</c>, <c>platform_admin</c> (données administratives seulement).</summary>
    public const string SupportAccounts = "POL-193";
}
