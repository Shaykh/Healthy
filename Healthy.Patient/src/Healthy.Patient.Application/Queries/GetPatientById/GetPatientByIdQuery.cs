using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.GetPatientById;

/// <summary>
/// Requête d'obtention d'un patient par son identifiant.
/// </summary>
public sealed record GetPatientByIdQuery(Guid PatientId) : IQuery<Result<PatientResponse>>;
