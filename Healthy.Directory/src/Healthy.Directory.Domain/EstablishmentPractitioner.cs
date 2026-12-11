using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Domain;

/// <summary>
/// Projection de <c>staff.membership-changed</c> (D10) : une appartenance à un établissement. Son identifiant est celui de l'appartenance.
/// Un établissement <c>verified</c> devient <c>published</c> quand il compte un praticien vérifié membre actif (RG-013) ; la vérification du professionnel
/// vient de <see cref="ProfessionalState"/>.
/// </summary>
public sealed class EstablishmentPractitioner : Entity, IEstablishmentScoped
{
    /// <summary>Statut d'une appartenance active.</summary>
    public const string ActiveStatus = "active";

    /// <summary>Rôle de praticien (RG-011).</summary>
    public const string PractitionerRole = "practitioner";

    private EstablishmentPractitioner()
    {
    }

    private EstablishmentPractitioner(Guid membershipId) : base(membershipId)
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Identifiant du professionnel ; absent tant que l'invitation n'est pas acceptée.</summary>
    public Guid? ProfessionalId { get; private set; }

    /// <summary>Rôles détenus dans l'établissement.</summary>
    public IReadOnlyList<string> Roles { get; private set; } = [];

    /// <summary>Statut de l'appartenance : <c>invited</c>, <c>active</c>, <c>revoked</c> ou <c>expired</c>.</summary>
    public string Status { get; private set; } = string.Empty;

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant : un événement plus ancien reçu en retard est ignoré.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Membre actif portant le rôle de praticien (la vérification du professionnel est lue ailleurs).</summary>
    public bool IsActivePractitioner => ProfessionalId.HasValue && Status == ActiveStatus && Roles.Contains(PractitionerRole);

    /// <summary>Crée la projection d'une appartenance.</summary>
    public static EstablishmentPractitioner Create(Guid membershipId, Guid establishmentId, Guid? professionalId, IReadOnlyList<string> roles, string status, DateTime occurredAt) => new(membershipId)
    {
        EstablishmentId = establishmentId,
        ProfessionalId = professionalId,
        Roles = roles.ToList(),
        Status = status,
        LastEventAt = occurredAt
    };

    /// <summary>Applique un nouvel état de l'appartenance ; un événement plus ancien que l'état courant est ignoré (livraison dans le désordre).</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(Guid? professionalId, IReadOnlyList<string> roles, string status, DateTime occurredAt)
    {
        if (occurredAt < LastEventAt)
            return false;

        ProfessionalId = professionalId;
        Roles = roles.ToList();
        Status = status;
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
