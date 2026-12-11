using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Common;

/// <summary>Construction de <c>staff.membership-changed</c> (consommé par Directory, Staff pour la synchronisation Keycloak, et Notification).</summary>
internal static class MembershipEvents
{
    /// <summary>Routing key de l'événement.</summary>
    public const string RoutingKey = "staff.membership-changed";

    /// <summary>Événement décrivant l'état courant de l'appartenance ; l'établissement figure dans l'enveloppe.</summary>
    public static MembershipChangedIntegrationEvent Changed(Membership membership, DateTime occurredAt) => new()
    {
        MembershipId = membership.Id,
        ProfessionalId = membership.ProfessionalId,
        Roles = membership.Roles.ToList(),
        Status = membership.Status.ToCode(),
        EstablishmentId = membership.EstablishmentId,
        OccurredOn = occurredAt
    };
}
