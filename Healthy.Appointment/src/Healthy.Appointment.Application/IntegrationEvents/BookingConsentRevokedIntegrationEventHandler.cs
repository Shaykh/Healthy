using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>Consomme <c>compliance.consent-revoked</c> (US-005 c1).</summary>
public sealed class BookingConsentRevokedIntegrationEventHandler(BookingConsentProjection projection) : IIntegrationEventHandler<ConsentRevokedIntegrationEvent>
{
    public Task HandleAsync(ConsentRevokedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        projection.ApplyAsync(integrationEvent.ConsentId, integrationEvent.PatientId, integrationEvent.Kind, revoked: true, cancellationToken);
}
