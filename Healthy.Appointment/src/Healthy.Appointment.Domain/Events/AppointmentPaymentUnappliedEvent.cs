using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>Événement de domaine levé quand un paiement réussi ne peut pas être appliqué ; son gestionnaire écrit <c>appointment.payment-unapplied</c> (D9).</summary>
public sealed record AppointmentPaymentUnappliedEvent(
    Guid AppointmentId,
    Guid EstablishmentId,
    Guid PaymentId,
    string ReasonCode,
    DateTime OccurredOn) : IDomainEvent, IEstablishmentScoped;
