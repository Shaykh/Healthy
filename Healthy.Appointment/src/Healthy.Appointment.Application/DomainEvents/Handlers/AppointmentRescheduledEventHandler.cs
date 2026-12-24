using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>Écrit <c>appointment.rescheduled.v2</c> par l'outbox (identifiants et instants seulement).</summary>
public sealed class AppointmentRescheduledEventHandler(IOutboxWriter outbox, ILogger<AppointmentRescheduledEventHandler> logger) : IDomainEventHandler<AppointmentRescheduledEvent>
{
    /// <summary>Clé de routage.</summary>
    public const string RoutingKey = "appointment.rescheduled.v2";

    public async Task HandleAsync(AppointmentRescheduledEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Appointment rescheduled: AppointmentId={AppointmentId}", domainEvent.AppointmentId);
        await outbox.EnqueueAsync(
            RoutingKey,
            new AppointmentRescheduledV2IntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                Code = domainEvent.Code,
                PatientId = domainEvent.PatientId,
                BookedByPatientId = domainEvent.BookedByPatientId,
                ProfessionalId = domainEvent.ProfessionalId,
                SiteId = domainEvent.SiteId,
                OldStart = domainEvent.OldStart,
                NewStart = domainEvent.NewStart,
                EstablishmentId = domainEvent.EstablishmentId,
                OccurredOn = domainEvent.OccurredOn
            },
            cancellationToken);
    }
}
