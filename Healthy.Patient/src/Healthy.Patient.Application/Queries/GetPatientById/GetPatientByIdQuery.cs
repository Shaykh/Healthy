using Healthy.Shared.Application.Cqrs;
using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.GetPatientById;

/// <summary>
/// Query to get a patient by ID.
/// </summary>
public sealed record GetPatientByIdQuery(Guid PatientId) : IQuery<Result<PatientResponse>>;
