using Healthy.Shared.Application.Common;
using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.CreatePatient;

/// <summary>
/// Command to create a new patient.
/// </summary>
public sealed record CreatePatientCommand(
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Email = null,
    string? PhoneNumber = null) : ICommand<Result<PatientResponse>>;
