namespace Healthy.Staff.Domain;

/// <summary>Statut de vérification d'un professionnel (§ 3 des spécifications « Comptes »).</summary>
public enum VerificationStatus
{
    /// <summary>Brouillon : profil en cours de saisie.</summary>
    Draft = 0,

    /// <summary>Soumis, en attente de la vérificatrice.</summary>
    Pending = 1,

    /// <summary>Vérifié.</summary>
    Verified = 2,

    /// <summary>Refusé (motif obligatoire, RG-014).</summary>
    Rejected = 3,

    /// <summary>Suspendu (RG-015).</summary>
    Suspended = 4
}

/// <summary>Codes du contrat (<c>draft</c>, <c>pending</c>, <c>verified</c>, <c>rejected</c>, <c>suspended</c>) des statuts de vérification.</summary>
public static class VerificationStatusExtensions
{
    /// <summary>Code du statut tel qu'exposé par l'API et les événements.</summary>
    public static string ToCode(this VerificationStatus status) => status switch
    {
        VerificationStatus.Draft => "draft",
        VerificationStatus.Pending => "pending",
        VerificationStatus.Verified => "verified",
        VerificationStatus.Rejected => "rejected",
        VerificationStatus.Suspended => "suspended",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}
