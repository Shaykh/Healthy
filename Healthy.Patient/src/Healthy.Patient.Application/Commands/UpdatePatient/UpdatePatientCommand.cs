using Healthy.Shared.Application.Common;
using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.UpdatePatient;

/// <summary>
/// Command to update an existing patient.
/// </summary>
public sealed record UpdatePatientCommand(
    Guid PatientId,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Email = null,
    string? PhoneNumber = null) : ICommand<Result<PatientResponse>>;
