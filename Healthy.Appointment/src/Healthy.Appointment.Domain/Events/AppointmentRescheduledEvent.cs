using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Événement de domaine levé lorsqu'un rendez-vous est reporté.
/// </summary>
public sealed record AppointmentRescheduledEvent(
    Guid AppointmentId,
    Guid PatientId,
    AppointmentTime OldAppointmentTime,
    AppointmentTime NewAppointmentTime) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
