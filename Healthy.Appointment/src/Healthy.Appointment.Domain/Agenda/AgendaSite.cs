using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>Projection de <c>directory.site-changed</c> (table <c>sites</c>, D4) : site actif ou non d'un établissement, pour valider le site d'une plage. L'identifiant est celui du site.</summary>
public sealed class AgendaSite : Entity, IEstablishmentScoped
{
    private AgendaSite()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Nom du site.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Site actif.</summary>
    public bool Active { get; private set; }

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Crée la projection d'un site.</summary>
    public static AgendaSite Create(Guid siteId, Guid establishmentId, string name, bool active, DateTime occurredAt) => new()
    {
        Id = siteId,
        EstablishmentId = establishmentId,
        Name = name,
        Active = active,
        LastEventAt = occurredAt
    };

    /// <summary>Applique un nouvel état ; un événement plus ancien que l'état courant est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(string name, bool active, DateTime occurredAt)
    {
        if (occurredAt < LastEventAt)
            return false;

        Name = name;
        Active = active;
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
