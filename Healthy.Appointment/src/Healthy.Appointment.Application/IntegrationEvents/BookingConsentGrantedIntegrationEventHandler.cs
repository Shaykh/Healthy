using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>Consomme <c>compliance.consent-granted</c> (US-005 c1).</summary>
public sealed class BookingConsentGrantedIntegrationEventHandler(BookingConsentProjection projection) : IIntegrationEventHandler<ConsentGrantedIntegrationEvent>
{
    public Task HandleAsync(ConsentGrantedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        projection.ApplyAsync(integrationEvent.ConsentId, integrationEvent.PatientId, integrationEvent.Kind, revoked: false, cancellationToken);
}
