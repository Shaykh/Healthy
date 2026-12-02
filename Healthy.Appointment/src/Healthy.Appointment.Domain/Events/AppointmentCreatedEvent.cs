using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Events;

namespace Healthy.Appointment.Domain.Events;

/// <summary>
/// Événement de domaine levé lorsqu'un rendez-vous est créé.
/// </summary>
public sealed record AppointmentCreatedEvent(
    Guid AppointmentId,
    PatientId PatientId,
    StaffId StaffId,
    AppointmentTime AppointmentTime) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
