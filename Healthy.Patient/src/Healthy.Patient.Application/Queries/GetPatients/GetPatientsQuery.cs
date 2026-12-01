using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.GetPatients;

/// <summary>
/// Requête d'obtention d'une liste paginée de patients, avec une recherche facultative.
/// </summary>
public sealed record GetPatientsQuery(
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<PatientResponse>>>;
