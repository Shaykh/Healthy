using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>Événement de domaine levé à l'échéance d'une retenue sans paiement ; son gestionnaire écrit <c>appointment.expired</c> (D4).</summary>
public sealed record AppointmentExpiredEvent(
    Guid AppointmentId,
    string Code,
    Guid EstablishmentId,
    Guid PatientId,
    Guid BookedByPatientId,
    DateTime OccurredOn) : IDomainEvent, IEstablishmentScoped;
