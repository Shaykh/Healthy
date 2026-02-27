using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Domain event raised when an appointment is completed.
/// </summary>
public sealed record AppointmentCompletedEvent(
    Guid AppointmentId,
    Guid PatientId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
