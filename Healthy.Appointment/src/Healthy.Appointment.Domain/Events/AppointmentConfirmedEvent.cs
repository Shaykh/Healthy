using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Événement de domaine levé lorsqu'un rendez-vous est confirmé.
/// </summary>
public sealed record AppointmentConfirmedEvent(
    Guid AppointmentId,
    Guid PatientId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
