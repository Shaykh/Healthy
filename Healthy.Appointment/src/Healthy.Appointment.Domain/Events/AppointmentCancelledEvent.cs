using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Événement de domaine levé lorsqu'un rendez-vous est annulé.
/// </summary>
public sealed record AppointmentCancelledEvent(
    Guid AppointmentId,
    Guid PatientId,
    string Reason) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
