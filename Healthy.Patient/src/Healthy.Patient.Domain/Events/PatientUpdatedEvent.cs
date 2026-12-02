using Healthy.Shared.Domain.Events;

namespace Healthy.Patient.Domain.Events;

/// <summary>
/// Événement de domaine levé à la mise à jour d'un patient.
/// </summary>
public sealed record PatientUpdatedEvent(
    Guid PatientId,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Email,
    string? PhoneNumber) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
