using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Domain event raised when an appointment is marked as no-show.
/// </summary>
public sealed record AppointmentNoShowEvent(
    Guid AppointmentId,
    Guid PatientId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
