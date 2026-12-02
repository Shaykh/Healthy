using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Événement de domaine levé lorsqu'un rendez-vous est terminé.
/// </summary>
public sealed record AppointmentCompletedEvent(
    Guid AppointmentId,
    Guid PatientId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
