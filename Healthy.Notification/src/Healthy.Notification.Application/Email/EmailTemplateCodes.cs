namespace Healthy.Notification.Application.Email;

/// <summary>Codes des gabarits d'e-mail (clé d'idempotence avec l'événement et le destinataire).</summary>
public static class EmailTemplateCodes
{
    /// <summary>Invitation à rejoindre un établissement.</summary>
    public const string MemberInvitation = "member-invitation";

    /// <summary>Profil professionnel vérifié.</summary>
    public const string ProfessionalVerified = "professional-verified";

    /// <summary>Profil professionnel refusé.</summary>
    public const string ProfessionalRejected = "professional-rejected";

    /// <summary>Professionnel suspendu.</summary>
    public const string ProfessionalSuspended = "professional-suspended";

    /// <summary>Établissement vérifié.</summary>
    public const string EstablishmentVerified = "establishment-verified";

    /// <summary>Établissement refusé.</summary>
    public const string EstablishmentRejected = "establishment-rejected";

    /// <summary>Établissement suspendu.</summary>
    public const string EstablishmentSuspended = "establishment-suspended";

    /// <summary>Alerte de soumission d'un profil professionnel.</summary>
    public const string VerificationAlertProfessional = "verification-alert-professional";

    /// <summary>Alerte de soumission d'un établissement.</summary>
    public const string VerificationAlertEstablishment = "verification-alert-establishment";

    /// <summary>Clé de destinataire de l'équipe de vérification.</summary>
    public const string VerificationTeamRecipient = "verification-team";
}
