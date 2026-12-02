using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.CreatePatient;

/// <summary>
/// Commande de création d'un patient.
/// </summary>
public sealed record CreatePatientCommand(
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Email = null,
    string? PhoneNumber = null) : ICommand<Result<PatientResponse>>;
