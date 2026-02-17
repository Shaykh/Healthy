using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Domain event raised when an appointment is rescheduled.
/// </summary>
public sealed record AppointmentRescheduledEvent(
    Guid AppointmentId,
    AppointmentTime OldAppointmentTime,
    AppointmentTime NewAppointmentTime) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
