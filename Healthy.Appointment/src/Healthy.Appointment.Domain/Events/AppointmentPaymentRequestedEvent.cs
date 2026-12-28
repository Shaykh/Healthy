using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>Événement de domaine levé à une réservation en ligne ; son gestionnaire écrit <c>appointment.payment-requested</c> (D3).</summary>
public sealed record AppointmentPaymentRequestedEvent(
    Guid AppointmentId,
    string Code,
    Guid EstablishmentId,
    Guid PatientId,
    Guid BookedByPatientId,
    int AmountXof,
    DateTime ExpiresAt,
    DateTime OccurredOn) : IDomainEvent, IEstablishmentScoped;
