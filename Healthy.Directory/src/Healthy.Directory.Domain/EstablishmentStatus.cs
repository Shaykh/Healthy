namespace Healthy.Directory.Domain;

/// <summary>Statut d'un établissement (§ 3 des spécifications « Comptes »).</summary>
public enum EstablishmentStatus
{
    /// <summary>Brouillon : en cours de saisie.</summary>
    Draft,

    /// <summary>Soumis, en attente de la décision de la vérificatrice (<c>pending_verification</c>).</summary>
    PendingVerification,

    /// <summary>Vérifié, pas encore publié (aucun praticien vérifié membre actif, RG-013).</summary>
    Verified,

    /// <summary>Vérifié et comptant au moins un praticien vérifié membre actif (RG-013).</summary>
    Published,

    /// <summary>Refusé avec un motif (RG-014) ; peut être corrigé et soumis à nouveau.</summary>
    Rejected,

    /// <summary>Suspendu (RG-015).</summary>
    Suspended
}

/// <summary>Codes du contrat (<c>openapi.yaml</c>) des statuts d'établissement.</summary>
public static class EstablishmentStatusExtensions
{
    /// <summary>Code du contrat : <c>draft</c>, <c>pending_verification</c>, <c>verified</c>, <c>published</c>, <c>rejected</c> ou <c>suspended</c>.</summary>
    public static string ToCode(this EstablishmentStatus status) => status switch
    {
        EstablishmentStatus.Draft => "draft",
        EstablishmentStatus.PendingVerification => "pending_verification",
        EstablishmentStatus.Verified => "verified",
        EstablishmentStatus.Published => "published",
        EstablishmentStatus.Rejected => "rejected",
        EstablishmentStatus.Suspended => "suspended",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown establishment status.")
    };
}

/// <summary>Types d'établissement du contrat.</summary>
public static class EstablishmentKinds
{
    /// <summary>Cabinet individuel : le créateur y est aussi praticien (RG-016).</summary>
    public const string Practice = "practice";

    /// <summary>Types acceptés (<c>EstablishmentInput.kind</c>).</summary>
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Practice, "clinic", "medical_centre", "hospital", "maternity"
    };
}
