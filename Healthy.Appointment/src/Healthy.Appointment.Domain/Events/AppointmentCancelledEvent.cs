using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Domain event raised when an appointment is cancelled.
/// </summary>
public sealed record AppointmentCancelledEvent(
    Guid AppointmentId,
    Guid PatientId,
    string Reason) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
