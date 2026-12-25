using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>Événement de domaine levé au déplacement d'un rendez-vous ; son gestionnaire écrit <c>appointment.rescheduled.v2</c> (praticien et site du nouveau créneau).</summary>
public sealed record AppointmentRescheduledEvent(
    Guid AppointmentId,
    string Code,
    Guid EstablishmentId,
    Guid PatientId,
    Guid BookedByPatientId,
    Guid ProfessionalId,
    Guid SiteId,
    Guid ActId,
    DateTime OldStart,
    DateTime OldEnd,
    Guid OldSiteId,
    DateTime NewStart,
    DateTime OccurredOn) : IDomainEvent, IEstablishmentScoped;
