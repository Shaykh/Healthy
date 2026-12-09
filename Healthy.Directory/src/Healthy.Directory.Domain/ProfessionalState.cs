namespace Healthy.Directory.Domain;

/// <summary>
/// État de vérification d'un professionnel, projection de <c>staff.professional-verified</c> et <c>staff.professional-suspended</c> (D10). Table transverse
/// (un professionnel peut exercer dans plusieurs établissements) : elle ne contient que l'identifiant et le statut, aucune donnée personnelle.
/// </summary>
public sealed class ProfessionalState
{
    /// <summary>Professionnel vérifié.</summary>
    public const string VerifiedStatus = "verified";

    /// <summary>Professionnel suspendu.</summary>
    public const string SuspendedStatus = "suspended";

    private ProfessionalState()
    {
    }

    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Statut : <see cref="VerifiedStatus"/> ou <see cref="SuspendedStatus"/>.</summary>
    public string Status { get; private set; } = string.Empty;

    /// <summary>Instant de la dernière mise à jour (UTC).</summary>
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Indique si le professionnel compte comme praticien vérifié (RG-011).</summary>
    public bool IsVerified => Status == VerifiedStatus;

    /// <summary>Crée l'état d'un professionnel.</summary>
    public static ProfessionalState Create(Guid professionalId, string status, DateTime now) => new()
    {
        ProfessionalId = professionalId,
        Status = status,
        UpdatedAt = now
    };

    /// <summary>Applique un nouveau statut ; un événement plus ancien que l'état courant est ignoré (livraison dans le désordre).</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(string status, DateTime occurredAt)
    {
        if (occurredAt < UpdatedAt)
            return false;

        Status = status;
        UpdatedAt = occurredAt;
        return true;
    }
}
