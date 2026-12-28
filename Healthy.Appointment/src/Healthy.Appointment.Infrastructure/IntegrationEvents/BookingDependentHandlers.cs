using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Appointment.Infrastructure.IntegrationEvents;

/// <summary>
/// <c>patient.dependent-added</c> alimente deux projections : les liens de responsabilité et le profil de la personne à charge (un seul gestionnaire par type d'événement est résolu).
/// Les deux sont idempotentes : une reprise après un échec entre les deux les rejoue sans effet de bord.
/// </summary>
public sealed class BookingDependentAddedIntegrationEventHandler(GuardianshipProjection<AppointmentDbContext> guardianships, BookingProfileProjection profiles)
    : IIntegrationEventHandler<DependentAddedIntegrationEvent>
{
    public async Task HandleAsync(DependentAddedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        await guardianships.ApplyAsync(integrationEvent, cancellationToken);
        await profiles.ApplyAsync(integrationEvent.DependentPatientId, integrationEvent.MissingFields, integrationEvent.OccurredOn, cancellationToken);
    }
}

/// <summary><c>patient.dependent-updated</c> : liens de responsabilité et profil de la personne à charge.</summary>
public sealed class BookingDependentUpdatedIntegrationEventHandler(GuardianshipProjection<AppointmentDbContext> guardianships, BookingProfileProjection profiles)
    : IIntegrationEventHandler<DependentUpdatedIntegrationEvent>
{
    public async Task HandleAsync(DependentUpdatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        await guardianships.ApplyAsync(integrationEvent, cancellationToken);
        await profiles.ApplyAsync(integrationEvent.DependentPatientId, integrationEvent.MissingFields, integrationEvent.OccurredOn, cancellationToken);
    }
}
