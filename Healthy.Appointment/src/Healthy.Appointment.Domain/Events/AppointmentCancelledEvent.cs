using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Événement de domaine levé à l'annulation d'un rendez-vous ; son gestionnaire écrit <c>appointment.cancelled.v2</c>. <b>Ne porte jamais le motif</b> (texte libre, V11) : il reste dans l'agrégat.
/// </summary>
public sealed record AppointmentCancelledEvent(
    Guid AppointmentId,
    string Code,
    Guid EstablishmentId,
    Guid PatientId,
    Guid BookedByPatientId,
    Guid ProfessionalId,
    Guid SiteId,
    Guid ActId,
    DateTime Start,
    DateTime End,
    string CancelledBy,
    DateTime OccurredOn,
    bool RefundEligible = true,
    bool WasConfirmed = true) : IDomainEvent, IEstablishmentScoped;
