using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>Événement de domaine levé à la réservation d'un rendez-vous ; son gestionnaire écrit <c>appointment.booked</c> dans l'outbox.</summary>
public sealed record AppointmentBookedEvent(
    Guid AppointmentId,
    string Code,
    Guid EstablishmentId,
    Guid PatientId,
    Guid BookedByPatientId,
    Guid ProfessionalId,
    Guid SiteId,
    Guid ActId,
    DateTime Start,
    string PaymentMode,
    int AmountXof,
    DateTime OccurredOn) : IDomainEvent, IEstablishmentScoped;
