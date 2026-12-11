using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Projection de <c>staff.membership-changed</c> (D8) : une appartenance à un établissement, pour retrouver les administrateurs à prévenir
/// (vérification, refus ou suspension de l'établissement). L'identifiant est celui de l'appartenance. Sous RLS (établissement de l'enveloppe de l'événement).
/// </summary>
public sealed class EstablishmentAdmin : Entity, IEstablishmentScoped
{
    /// <summary>Rôle d'administrateur d'établissement.</summary>
    public const string AdminRole = "establishment_admin";

    /// <summary>Statut d'une appartenance active.</summary>
    public const string ActiveStatus = "active";

    private EstablishmentAdmin()
    {
    }

    private EstablishmentAdmin(Guid membershipId) : base(membershipId)
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Identifiant du professionnel ; absent tant que l'invitation n'est pas acceptée.</summary>
    public Guid? ProfessionalId { get; private set; }

    /// <summary>Indique que le membre est actif et porte le rôle <c>establishment_admin</c>.</summary>
    public bool IsActiveAdmin { get; private set; }

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant : un événement plus ancien reçu en retard est ignoré.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Crée la projection d'une appartenance.</summary>
    public static EstablishmentAdmin Create(Guid membershipId, Guid establishmentId, Guid? professionalId, IReadOnlyList<string> roles, string status, DateTime occurredAt) => new(membershipId)
    {
        EstablishmentId = establishmentId,
        ProfessionalId = professionalId,
        IsActiveAdmin = Evaluate(professionalId, roles, status),
        LastEventAt = occurredAt
    };

    /// <summary>Applique un nouvel état de l'appartenance ; un événement plus ancien que l'état courant est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(Guid? professionalId, IReadOnlyList<string> roles, string status, DateTime occurredAt)
    {
        if (occurredAt < LastEventAt)
            return false;

        ProfessionalId = professionalId;
        IsActiveAdmin = Evaluate(professionalId, roles, status);
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    private static bool Evaluate(Guid? professionalId, IReadOnlyList<string> roles, string status) =>
        professionalId.HasValue && status == ActiveStatus && roles.Contains(AdminRole);
}
