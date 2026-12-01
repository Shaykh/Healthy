namespace Healthy.Patient.Application.DTOs;

/// <summary>
/// Requête de mise à jour d'un patient.
/// </summary>
public sealed record UpdatePatientRequest
{
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public DateOnly DateOfBirth { get; init; }
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
}
