using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Domain event raised when an appointment is created.
/// </summary>
public sealed record AppointmentCreatedEvent(
    Guid AppointmentId,
    PatientId PatientId,
    StaffId StaffId,
    AppointmentTime AppointmentTime) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
