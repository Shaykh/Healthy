using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.DeletePatient;

/// <summary>
/// Command to delete (soft delete) a patient.
/// </summary>
public sealed record DeletePatientCommand(Guid PatientId) : ICommand<Result>;
