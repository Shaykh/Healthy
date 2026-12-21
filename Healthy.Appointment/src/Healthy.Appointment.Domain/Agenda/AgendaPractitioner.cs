using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// Projection de <c>staff.membership-changed</c> (table <c>establishment_practitioners</c>, D4) : appartenance d'un professionnel à un établissement. L'identifiant est celui
/// de l'appartenance (clé d'idempotence de l'événement). La suspension et le nom affiché sont dans <see cref="ProfessionalState"/> (événements sans établissement).
/// </summary>
public sealed class AgendaPractitioner : Entity, IEstablishmentScoped
{
    /// <summary>Statut d'une appartenance active.</summary>
    public const string ActiveStatus = "active";

    /// <summary>Rôle de praticien.</summary>
    public const string PractitionerRole = "practitioner";

    private AgendaPractitioner()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Professionnel ; absent tant que l'invitation n'est pas acceptée.</summary>
    public Guid? ProfessionalId { get; private set; }

    /// <summary>Rôles détenus dans l'établissement.</summary>
    public IReadOnlyList<string> Roles { get; private set; } = [];

    /// <summary>Statut : <c>invited</c>, <c>active</c>, <c>revoked</c> ou <c>expired</c>.</summary>
    public string Status { get; private set; } = string.Empty;

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Membre actif qui porte le rôle de praticien (la suspension est lue dans <see cref="ProfessionalState"/>).</summary>
    public bool IsActivePractitioner => ProfessionalId.HasValue && Status == ActiveStatus && Roles.Contains(PractitionerRole);

    /// <summary>Crée la projection d'une appartenance.</summary>
    public static AgendaPractitioner Create(Guid membershipId, Guid establishmentId, Guid? professionalId, IReadOnlyList<string> roles, string status, DateTime occurredAt)
    {
        var practitioner = new AgendaPractitioner { EstablishmentId = establishmentId };
        practitioner.Id = membershipId;
        practitioner.Apply(professionalId, roles, status, occurredAt);
        return practitioner;
    }

    /// <summary>Applique un nouvel état ; un événement plus ancien que l'état courant est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(Guid? professionalId, IReadOnlyList<string> roles, string status, DateTime occurredAt)
    {
        if (LastEventAt != default && occurredAt < LastEventAt)
            return false;

        ProfessionalId = professionalId;
        Roles = roles.ToList();
        Status = status;
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
