using Healthy.Shared.Application.Common;
using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.UpdateLastActivityDate;

/// <summary>
/// Command to update a patient's last activity date.
/// </summary>
public sealed record UpdateLastActivityDateCommand(Guid PatientId) : ICommand<Result<PatientResponse>>;
