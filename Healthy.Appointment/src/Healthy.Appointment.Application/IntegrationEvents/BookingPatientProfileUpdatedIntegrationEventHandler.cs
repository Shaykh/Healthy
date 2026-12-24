using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>Consomme <c>patient.profile-updated</c> : champs manquants du profil (US-003 c1).</summary>
public sealed class BookingPatientProfileUpdatedIntegrationEventHandler(BookingProfileProjection projection) : IIntegrationEventHandler<PatientProfileUpdatedIntegrationEvent>
{
    public Task HandleAsync(PatientProfileUpdatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        projection.ApplyAsync(integrationEvent.PatientId, integrationEvent.MissingFields, integrationEvent.OccurredOn, cancellationToken);
}
