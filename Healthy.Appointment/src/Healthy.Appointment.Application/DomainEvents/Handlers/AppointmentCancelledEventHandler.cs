using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>Écrit <c>appointment.cancelled.v2</c> par l'outbox : jamais le motif d'annulation (V11), ni aucun texte libre.</summary>
public sealed class AppointmentCancelledEventHandler(IOutboxWriter outbox, ILogger<AppointmentCancelledEventHandler> logger) : IDomainEventHandler<AppointmentCancelledEvent>
{
    /// <summary>Clé de routage.</summary>
    public const string RoutingKey = "appointment.cancelled.v2";

    public async Task HandleAsync(AppointmentCancelledEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Appointment cancelled: AppointmentId={AppointmentId}, CancelledBy={CancelledBy}", domainEvent.AppointmentId, domainEvent.CancelledBy);
        await outbox.EnqueueAsync(
            RoutingKey,
            new AppointmentCancelledV2IntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                Code = domainEvent.Code,
                PatientId = domainEvent.PatientId,
                BookedByPatientId = domainEvent.BookedByPatientId,
                ProfessionalId = domainEvent.ProfessionalId,
                SiteId = domainEvent.SiteId,
                Start = domainEvent.Start,
                CancelledBy = domainEvent.CancelledBy,
                RefundEligible = domainEvent.RefundEligible,
                WasConfirmed = domainEvent.WasConfirmed,
                EstablishmentId = domainEvent.EstablishmentId,
                OccurredOn = domainEvent.OccurredOn
            },
            cancellationToken);
    }
}
