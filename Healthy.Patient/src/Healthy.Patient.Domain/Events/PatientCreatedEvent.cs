using Healthy.Shared.Domain.Events;

namespace Healthy.Patient.Domain.Events;

/// <summary>
/// Domain event raised when a patient is created.
/// </summary>
public sealed record PatientCreatedEvent(
    Guid PatientId,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Email,
    string? PhoneNumber) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
