namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Integration event published when a patient is updated.
/// </summary>
public sealed record PatientUpdatedIntegrationEvent : IntegrationEvent
{
    public Guid PatientId { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public DateOnly DateOfBirth { get; init; }
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
}
