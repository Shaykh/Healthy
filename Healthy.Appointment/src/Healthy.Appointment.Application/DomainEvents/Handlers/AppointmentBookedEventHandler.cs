using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>Écrit <c>appointment.booked</c> par l'outbox (identifiants seulement, V10).</summary>
public sealed class AppointmentBookedEventHandler(IOutboxWriter outbox, ILogger<AppointmentBookedEventHandler> logger) : IDomainEventHandler<AppointmentBookedEvent>
{
    /// <summary>Clé de routage.</summary>
    public const string RoutingKey = "appointment.booked";

    public async Task HandleAsync(AppointmentBookedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Appointment booked: AppointmentId={AppointmentId}", domainEvent.AppointmentId);
        await outbox.EnqueueAsync(
            RoutingKey,
            new AppointmentBookedIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                Code = domainEvent.Code,
                PatientId = domainEvent.PatientId,
                BookedByPatientId = domainEvent.BookedByPatientId,
                ProfessionalId = domainEvent.ProfessionalId,
                SiteId = domainEvent.SiteId,
                ActId = domainEvent.ActId,
                Start = domainEvent.Start,
                PaymentMode = domainEvent.PaymentMode,
                AmountXof = domainEvent.AmountXof,
                EstablishmentId = domainEvent.EstablishmentId,
                OccurredOn = domainEvent.OccurredOn
            },
            cancellationToken);
    }
}
