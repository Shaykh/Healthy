namespace Healthy.Patient.Application.DTOs;

/// <summary>
/// Response for patient information.
/// </summary>
public sealed record PatientResponse
{
    public Guid Id { get; init; }
    public string PatientNumber { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public DateOnly DateOfBirth { get; init; }
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
    public DateTimeOffset LastActivityDate { get; init; }
}
