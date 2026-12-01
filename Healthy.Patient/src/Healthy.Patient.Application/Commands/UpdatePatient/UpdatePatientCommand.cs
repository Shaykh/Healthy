using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.UpdatePatient;

/// <summary>
/// Commande de mise à jour d'un patient existant.
/// </summary>
public sealed record UpdatePatientCommand(
    Guid PatientId,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    string? Email = null,
    string? PhoneNumber = null) : ICommand<Result<PatientResponse>>;
